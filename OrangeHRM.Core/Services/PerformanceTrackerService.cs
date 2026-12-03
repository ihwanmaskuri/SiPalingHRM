using Microsoft.EntityFrameworkCore;
using OrangeHRM.Data;
using OrangeHRM.Entities;

namespace OrangeHRM.Core.Services;

public record TrackerListItem(int Id, int EmpNumber, string EmployeeName, string Name, IReadOnlyList<string> Reviewers,
    DateTime? AddedDate, DateTime? ModifiedDate, int LogCount);

public record TrackerDetail(int Id, int EmpNumber, string EmployeeName, string Name, IReadOnlyList<int> ReviewerEmpNumbers,
    IReadOnlyList<string> ReviewerNames, DateTime? AddedDate);

public record TrackerLogItem(int Id, string? Log, string? Comment, bool Positive, int? ReviewerEmpNumber, string? ReviewerName,
    DateTime? AddedDate, DateTime? ModifiedDate);

public interface IPerformanceTrackerService
{
    /// <param name="ownerEmpNumber">Hanya tracker milik employee ini (My Trackers).</param>
    /// <param name="reviewerEmpNumber">Hanya tracker dengan reviewer ini (Employee Trackers untuk reviewer).</param>
    Task<List<TrackerListItem>> ListAsync(int? ownerEmpNumber, int? reviewerEmpNumber, int? filterEmpNumber, CancellationToken ct = default);
    Task<TrackerDetail?> GetAsync(int id, CancellationToken ct = default);
    Task<PerformanceTracker> SaveAsync(int id, int empNumber, string name, IReadOnlyCollection<int> reviewerEmpNumbers, int? userId, CancellationToken ct = default);
    /// <summary>Soft delete (status = 2) seperti OrangeHRM.</summary>
    Task<int> DeleteAsync(IReadOnlyCollection<int> ids, CancellationToken ct = default);
    Task<bool> IsReviewerAsync(int trackerId, int empNumber, CancellationToken ct = default);

    Task<List<TrackerLogItem>> GetLogsAsync(int trackerId, CancellationToken ct = default);
    Task<PerformanceTrackerLog?> GetLogAsync(int logId, CancellationToken ct = default);
    Task<PerformanceTrackerLog> SaveLogAsync(int logId, int trackerId, int reviewerEmpNumber, int? userId, string log, string comment, bool positive, CancellationToken ct = default);
    Task<int> DeleteLogsAsync(IReadOnlyCollection<int> logIds, CancellationToken ct = default);
}

public class PerformanceTrackerService(OrangeHRMContext db) : IPerformanceTrackerService
{
    public async Task<List<TrackerListItem>> ListAsync(int? ownerEmpNumber, int? reviewerEmpNumber, int? filterEmpNumber, CancellationToken ct = default)
    {
        var q = db.PerformanceTrackers.AsNoTracking().Where(t => t.Status != PerformanceTracker.StatusDeleted);
        if (ownerEmpNumber is int o) q = q.Where(t => t.EmpNumber == o);
        if (reviewerEmpNumber is int r) q = q.Where(t => db.PerformanceTrackerReviewers.Any(x => x.PerformanceTrackId == t.Id && x.ReviewerEmpNumber == r));
        if (filterEmpNumber is int f) q = q.Where(t => t.EmpNumber == f);
        var trackers = await q.OrderByDescending(t => t.ModifiedDate ?? t.AddedDate).ThenByDescending(t => t.Id).Take(1000).ToListAsync(ct);

        var ids = trackers.Select(t => t.Id).ToList();
        var reviewers = await db.PerformanceTrackerReviewers.AsNoTracking().Where(x => ids.Contains(x.PerformanceTrackId)).ToListAsync(ct);
        var logs = await db.PerformanceTrackerLogs.AsNoTracking()
            .Where(l => l.TrackerId != null && ids.Contains(l.TrackerId.Value) && l.Status != PerformanceTrackerLog.StatusDeleted)
            .GroupBy(l => l.TrackerId!.Value).Select(g => new { g.Key, N = g.Count() }).ToDictionaryAsync(x => x.Key, x => x.N, ct);
        var names = await NamesAsync(trackers.Select(t => t.EmpNumber).Concat(reviewers.Select(x => x.ReviewerEmpNumber)), ct);

        return trackers.Select(t => new TrackerListItem(t.Id, t.EmpNumber, names.GetValueOrDefault(t.EmpNumber) ?? $"#{t.EmpNumber}", t.Name,
            reviewers.Where(x => x.PerformanceTrackId == t.Id).Select(x => names.GetValueOrDefault(x.ReviewerEmpNumber) ?? $"#{x.ReviewerEmpNumber}").ToList(),
            t.AddedDate, t.ModifiedDate, logs.GetValueOrDefault(t.Id))).ToList();
    }

    public async Task<TrackerDetail?> GetAsync(int id, CancellationToken ct = default)
    {
        var t = await db.PerformanceTrackers.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id && x.Status != PerformanceTracker.StatusDeleted, ct);
        if (t is null) return null;
        var reviewers = await db.PerformanceTrackerReviewers.AsNoTracking().Where(x => x.PerformanceTrackId == id).Select(x => x.ReviewerEmpNumber).ToListAsync(ct);
        var names = await NamesAsync(reviewers.Append(t.EmpNumber), ct);
        return new TrackerDetail(t.Id, t.EmpNumber, names.GetValueOrDefault(t.EmpNumber) ?? $"#{t.EmpNumber}", t.Name, reviewers,
            reviewers.Select(r => names.GetValueOrDefault(r) ?? $"#{r}").ToList(), t.AddedDate);
    }

    public async Task<PerformanceTracker> SaveAsync(int id, int empNumber, string name, IReadOnlyCollection<int> reviewerEmpNumbers, int? userId, CancellationToken ct = default)
    {
        name = (name ?? "").Trim();
        if (name.Length == 0) throw new BusinessRuleException("Tracker name wajib diisi.");
        if (name.Length > 200) throw new BusinessRuleException("Tracker name maksimal 200 karakter.");
        var reviewers = reviewerEmpNumbers.Distinct().ToList();
        if (reviewers.Count == 0) throw new BusinessRuleException("Minimal satu reviewer.");
        if (reviewers.Contains(empNumber)) throw new BusinessRuleException("Employee tidak bisa menjadi reviewer tracker miliknya sendiri.");
        if (!await db.Employees.AnyAsync(e => e.EmpNumber == empNumber && e.PurgedAt == null && e.TerminationId == null, ct))
            throw new BusinessRuleException("Employee tidak valid atau sudah tidak aktif.");
        if (await db.Employees.CountAsync(e => reviewers.Contains(e.EmpNumber) && e.PurgedAt == null && e.TerminationId == null, ct) != reviewers.Count)
            throw new BusinessRuleException("Reviewer harus employee aktif.");

        var now = DateTime.Now;
        PerformanceTracker t;
        if (id == 0)
        {
            t = new PerformanceTracker { EmpNumber = empNumber, AddedDate = now, AddedBy = userId, Status = PerformanceTracker.StatusActive };
            db.PerformanceTrackers.Add(t);
        }
        else
        {
            t = await db.PerformanceTrackers.FirstOrDefaultAsync(x => x.Id == id && x.Status != PerformanceTracker.StatusDeleted, ct)
                ?? throw new BusinessRuleException("Tracker tidak ditemukan.");
            if (t.EmpNumber != empNumber && await db.PerformanceTrackerLogs.AnyAsync(l => l.TrackerId == id && l.Status != PerformanceTrackerLog.StatusDeleted, ct))
                throw new BusinessRuleException("Employee tidak bisa diganti karena tracker sudah memiliki log.");
            t.EmpNumber = empNumber;
        }
        t.Name = name;
        t.ModifiedDate = now;
        await db.SaveChangesAsync(ct);

        var current = await db.PerformanceTrackerReviewers.Where(x => x.PerformanceTrackId == t.Id).ToListAsync(ct);
        db.PerformanceTrackerReviewers.RemoveRange(current.Where(x => !reviewers.Contains(x.ReviewerEmpNumber)));
        foreach (var r in reviewers.Where(r => current.All(x => x.ReviewerEmpNumber != r)))
            db.PerformanceTrackerReviewers.Add(new PerformanceTrackerReviewer { PerformanceTrackId = t.Id, ReviewerEmpNumber = r, AddedDate = now, Status = 1 });
        await db.SaveChangesAsync(ct);
        return t;
    }

    public async Task<int> DeleteAsync(IReadOnlyCollection<int> ids, CancellationToken ct = default)
    {
        var list = await db.PerformanceTrackers.Where(t => ids.Contains(t.Id) && t.Status != PerformanceTracker.StatusDeleted).ToListAsync(ct);
        foreach (var t in list) { t.Status = PerformanceTracker.StatusDeleted; t.ModifiedDate = DateTime.Now; }
        await db.SaveChangesAsync(ct);
        return list.Count;
    }

    public Task<bool> IsReviewerAsync(int trackerId, int empNumber, CancellationToken ct = default) =>
        db.PerformanceTrackerReviewers.AnyAsync(x => x.PerformanceTrackId == trackerId && x.ReviewerEmpNumber == empNumber, ct);

    public async Task<List<TrackerLogItem>> GetLogsAsync(int trackerId, CancellationToken ct = default)
    {
        var logs = await db.PerformanceTrackerLogs.AsNoTracking()
            .Where(l => l.TrackerId == trackerId && l.Status != PerformanceTrackerLog.StatusDeleted)
            .OrderByDescending(l => l.AddedDate).ThenByDescending(l => l.Id).ToListAsync(ct);
        var names = await NamesAsync(logs.Where(l => l.ReviewerEmpNumber != null).Select(l => l.ReviewerEmpNumber!.Value), ct);
        return logs.Select(l => new TrackerLogItem(l.Id, l.Log, l.Comment, l.Achievement != PerformanceTrackerLog.Negative, l.ReviewerEmpNumber,
            l.ReviewerEmpNumber is int r ? names.GetValueOrDefault(r) : null, l.AddedDate, l.ModifiedDate)).ToList();
    }

    public Task<PerformanceTrackerLog?> GetLogAsync(int logId, CancellationToken ct = default) =>
        db.PerformanceTrackerLogs.AsNoTracking().FirstOrDefaultAsync(l => l.Id == logId && l.Status != PerformanceTrackerLog.StatusDeleted, ct);

    public async Task<PerformanceTrackerLog> SaveLogAsync(int logId, int trackerId, int reviewerEmpNumber, int? userId, string log, string comment, bool positive,
        CancellationToken ct = default)
    {
        log = (log ?? "").Trim();
        comment = (comment ?? "").Trim();
        if (log.Length == 0) throw new BusinessRuleException("Log wajib diisi.");
        if (log.Length > 150) throw new BusinessRuleException("Log maksimal 150 karakter.");
        if (comment.Length == 0) throw new BusinessRuleException("Comment wajib diisi.");
        if (comment.Length > 3000) throw new BusinessRuleException("Comment maksimal 3000 karakter.");
        if (!await db.PerformanceTrackers.AnyAsync(t => t.Id == trackerId && t.Status != PerformanceTracker.StatusDeleted, ct))
            throw new BusinessRuleException("Tracker tidak ditemukan.");

        var now = DateTime.Now;
        PerformanceTrackerLog entry;
        if (logId == 0)
        {
            entry = new PerformanceTrackerLog { TrackerId = trackerId, ReviewerEmpNumber = reviewerEmpNumber, AddedDate = now, Status = PerformanceTrackerLog.StatusActive };
            db.PerformanceTrackerLogs.Add(entry);
        }
        else
        {
            entry = await db.PerformanceTrackerLogs.FirstOrDefaultAsync(l => l.Id == logId && l.TrackerId == trackerId && l.Status != PerformanceTrackerLog.StatusDeleted, ct)
                    ?? throw new BusinessRuleException("Log tidak ditemukan.");
        }
        entry.Log = log;
        entry.Comment = comment;
        entry.Achievement = positive ? PerformanceTrackerLog.Positive : PerformanceTrackerLog.Negative;
        entry.ModifiedDate = now;
        entry.UserId = userId;
        await db.SaveChangesAsync(ct);

        var tracker = await db.PerformanceTrackers.FirstAsync(t => t.Id == trackerId, ct);
        tracker.ModifiedDate = now;
        await db.SaveChangesAsync(ct);
        return entry;
    }

    public async Task<int> DeleteLogsAsync(IReadOnlyCollection<int> logIds, CancellationToken ct = default)
    {
        var list = await db.PerformanceTrackerLogs.Where(l => logIds.Contains(l.Id) && l.Status != PerformanceTrackerLog.StatusDeleted).ToListAsync(ct);
        foreach (var l in list) { l.Status = PerformanceTrackerLog.StatusDeleted; l.ModifiedDate = DateTime.Now; }
        await db.SaveChangesAsync(ct);
        return list.Count;
    }

    private async Task<Dictionary<int, string>> NamesAsync(IEnumerable<int> empNumbers, CancellationToken ct)
    {
        var ids = empNumbers.Distinct().ToList();
        return await db.Employees.AsNoTracking().Where(e => ids.Contains(e.EmpNumber))
            .ToDictionaryAsync(e => e.EmpNumber, e => e.FirstName + " " + e.LastName + (e.TerminationId != null ? " (Past Employee)" : ""), ct);
    }
}
