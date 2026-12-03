using Microsoft.EntityFrameworkCore;
using OrangeHRM.Core.Models;
using OrangeHRM.Data;
using OrangeHRM.Entities;

namespace OrangeHRM.Core.Services;

public record TimeAtWork(string State, DateTime? PunchedInAt, decimal TodayHours, DateTime WeekStart, IReadOnlyList<decimal> WeekHours)
{
    public decimal WeekTotal => WeekHours.Sum();
}

public record MyActions(int LeaveToApprove, int TimesheetsToApprove, int ReviewsToEvaluate, int SelfReviews, int CandidatesToInterview, int ClaimsToApprove)
{
    public int Total => LeaveToApprove + TimesheetsToApprove + ReviewsToEvaluate + SelfReviews + CandidatesToInterview + ClaimsToApprove;
}

public record OnLeaveToday(int EmpNumber, string Name, string? JobTitle, string LeaveType, decimal LengthDays, TimeSpan? StartTime, TimeSpan? EndTime);
public record DistributionItem(string Name, int Count);

public interface IDashboardService
{
    /// <summary>Angka ringkas perusahaan (hanya ditampilkan untuk Admin).</summary>
    Task<DashboardStats> GetStatsAsync(CancellationToken ct = default);
    Task<TimeAtWork> GetTimeAtWorkAsync(int empNumber, DateTime? today = null, CancellationToken ct = default);
    /// <param name="subordinates">null = Admin (semua employee).</param>
    Task<MyActions> GetMyActionsAsync(int? empNumber, IReadOnlyCollection<int>? subordinates, CancellationToken ct = default);
    /// <param name="scope">null = semua employee.</param>
    Task<List<OnLeaveToday>> GetEmployeesOnLeaveTodayAsync(IReadOnlyCollection<int>? scope, DateTime? today = null, CancellationToken ct = default);
    Task<List<DistributionItem>> GetSubunitDistributionAsync(CancellationToken ct = default);
    Task<List<DistributionItem>> GetLocationDistributionAsync(CancellationToken ct = default);
}

public class DashboardService(OrangeHRMContext db) : IDashboardService
{
    private static readonly short?[] ActiveLeave = { LeaveStatusCode.PendingApproval, LeaveStatusCode.Scheduled, LeaveStatusCode.Taken };

    public async Task<TimeAtWork> GetTimeAtWorkAsync(int empNumber, DateTime? today = null, CancellationToken ct = default)
    {
        var day = (today ?? DateTime.Today).Date;
        var weekStart = TimesheetService.WeekOf(day, 1).Start;   // Senin
        var weekEnd = weekStart.AddDays(7);
        long emp = empNumber;
        var records = await db.AttendanceRecords.AsNoTracking()
            .Where(a => a.EmpNumber == emp && a.PunchInUserTime >= weekStart && a.PunchInUserTime < weekEnd)
            .ToListAsync(ct);
        var nowUtc = DateTime.UtcNow;
        var hours = new decimal[7];
        foreach (var r in records.Where(r => r.PunchInUtcTime.HasValue && r.PunchInUserTime.HasValue))
        {
            var end = r.PunchOutUtcTime ?? (r.PunchInUserTime!.Value.Date == DateTime.Today ? nowUtc : r.PunchInUtcTime!.Value);
            var h = (decimal)Math.Max(0, (end - r.PunchInUtcTime!.Value).TotalHours);
            hours[(r.PunchInUserTime!.Value.Date - weekStart).Days] += h;
        }
        var latest = await db.AttendanceRecords.AsNoTracking().Where(a => a.EmpNumber == emp)
            .OrderByDescending(a => a.PunchInUtcTime).ThenByDescending(a => a.Id).FirstOrDefaultAsync(ct);
        var state = latest?.State == AttendanceRecord.StatePunchedIn ? AttendanceRecord.StatePunchedIn : AttendanceRecord.StatePunchedOut;
        var idx = (day - weekStart).Days;
        return new TimeAtWork(state, latest?.State == AttendanceRecord.StatePunchedIn ? latest.PunchInUserTime : null,
            Math.Round(hours[idx], 2), weekStart, hours.Select(h => Math.Round(h, 2)).ToList());
    }

    public async Task<MyActions> GetMyActionsAsync(int? empNumber, IReadOnlyCollection<int>? subordinates, CancellationToken ct = default)
    {
        // employee yang dikelola (bukan diri sendiri); Admin = semua
        IQueryable<int> managed = subordinates is null
            ? db.Employees.Where(e => e.EmpNumber != empNumber).Select(e => e.EmpNumber)
            : db.Employees.Where(e => subordinates.Contains(e.EmpNumber) && e.EmpNumber != empNumber).Select(e => e.EmpNumber);
        var canManage = subordinates is null || subordinates.Count > 0;

        var leave = canManage
            ? await db.LeaveRequests.CountAsync(r => managed.Contains(r.EmpNumber) && r.Leaves.Any(l => l.Status == LeaveStatusCode.PendingApproval), ct)
            : 0;
        var timesheets = canManage
            ? await db.Timesheets.CountAsync(t => t.State == Timesheet.Submitted && managed.Select(m => (long)m).Contains(t.EmpNumber), ct)
            : 0;
        var claims = canManage
            ? await db.ClaimRequests.CountAsync(c => c.IsDeleted == 0 && c.Status == ClaimStatus.Submitted && c.EmpNumber != null && managed.Contains(c.EmpNumber.Value), ct)
            : 0;

        int reviews = 0, selfReviews = 0, interviews = 0;
        if (empNumber is int me)
        {
            var open = new int?[] { PerformanceReviewStatus.Activated, PerformanceReviewStatus.InProgress };
            reviews = await db.Reviewers.CountAsync(v => v.EmpNumber == me && v.GroupId == Reviewer.GroupSupervisor && v.Status != Reviewer.StatusCompleted
                && db.PerformanceReviews.Any(r => r.Id == v.ReviewId && open.Contains(r.StatusId)), ct);
            selfReviews = await db.Reviewers.CountAsync(v => v.EmpNumber == me && v.GroupId == Reviewer.GroupEmployee && v.Status != Reviewer.StatusCompleted
                && db.PerformanceReviews.Any(r => r.Id == v.ReviewId && open.Contains(r.StatusId)), ct);
            interviews = await db.JobCandidateVacancies.CountAsync(cv => cv.Status == RecruitmentStatus.InterviewScheduled
                && db.JobInterviews.Any(i => i.CandidateVacancyId == cv.Id && db.JobInterviewInterviewers.Any(x => x.InterviewId == i.Id && x.InterviewerEmpNumber == me)), ct);
        }
        return new MyActions(leave, timesheets, reviews, selfReviews, interviews, claims);
    }

    public async Task<List<OnLeaveToday>> GetEmployeesOnLeaveTodayAsync(IReadOnlyCollection<int>? scope, DateTime? today = null, CancellationToken ct = default)
    {
        var day = (today ?? DateTime.Today).Date;
        var q = from l in db.Leaves.AsNoTracking()
                join e in db.Employees.AsNoTracking() on l.EmpNumber equals e.EmpNumber
                join t in db.LeaveTypes.AsNoTracking() on l.LeaveTypeId equals t.Id
                where l.Date == day && ActiveLeave.Contains(l.Status) && e.PurgedAt == null && e.TerminationId == null
                select new { l.EmpNumber, e.FirstName, e.LastName, JobTitle = e.JobTitle != null ? e.JobTitle.Title : null, Type = t.Name, l.LengthDays, l.StartTime, l.EndTime };
        if (scope is not null) q = q.Where(x => scope.Contains(x.EmpNumber));
        var rows = await q.OrderBy(x => x.FirstName).ThenBy(x => x.LastName).Take(200).ToListAsync(ct);
        return rows.Select(x => new OnLeaveToday(x.EmpNumber, x.FirstName + " " + x.LastName, x.JobTitle, x.Type, x.LengthDays ?? 0, x.StartTime, x.EndTime)).ToList();
    }

    /// <summary>Jumlah employee aktif per sub unit level 1 (anak root); sub unit di bawahnya dijumlahkan ke induknya.</summary>
    public async Task<List<DistributionItem>> GetSubunitDistributionAsync(CancellationToken ct = default)
    {
        var tree = await new OrganizationService(db).GetSubunitTreeAsync(ct);
        var byId = tree.ToDictionary(n => n.Id);
        int? TopLevel(int id)
        {
            var n = byId.GetValueOrDefault(id);
            while (n is not null && n.ParentId is int p && byId.TryGetValue(p, out var parent) && parent.ParentId is not null) n = parent;
            return n?.Id;   // anak langsung root, atau root sendiri
        }
        var counts = await db.Employees.AsNoTracking().Where(e => e.PurgedAt == null && e.TerminationId == null)
            .GroupBy(e => e.SubunitId).Select(g => new { g.Key, N = g.Count() }).ToListAsync(ct);
        return counts.GroupBy(c => c.Key is int s ? TopLevel(s) : null)
            .Select(g => new DistributionItem(g.Key is int id && byId.TryGetValue(id, out var unit) ? unit.Name : "Unassigned", g.Sum(x => x.N)))
            .OrderByDescending(x => x.Count).ThenBy(x => x.Name).ToList();
    }

    public async Task<List<DistributionItem>> GetLocationDistributionAsync(CancellationToken ct = default)
    {
        var active = db.Employees.Where(e => e.PurgedAt == null && e.TerminationId == null).Select(e => e.EmpNumber);
        var rows = await (from l in db.EmpLocations.AsNoTracking()
                          join place in db.Locations.AsNoTracking() on l.LocationId equals place.Id
                          where active.Contains(l.EmpNumber)
                          group l by place.Name into g
                          select new { Name = g.Key, N = g.Count() }).ToListAsync(ct);
        var withLocation = await db.EmpLocations.Where(l => active.Contains(l.EmpNumber)).Select(l => l.EmpNumber).Distinct().CountAsync(ct);
        var unassigned = await active.CountAsync(ct) - withLocation;
        var list = rows.Select(r => new DistributionItem(r.Name, r.N)).OrderByDescending(x => x.Count).ThenBy(x => x.Name).ToList();
        if (unassigned > 0) list.Add(new DistributionItem("Unassigned", unassigned));
        return list;
    }

    public async Task<DashboardStats> GetStatsAsync(CancellationToken ct = default)
    {
        var today = DateTime.Today;
        var tomorrow = today.AddDays(1);

        var totalEmployees = await db.Employees.CountAsync(e => e.PurgedAt == null && e.TerminationId == null, ct);

        var onLeaveToday = await db.Leaves
            .Where(l => l.Date == today &&
                        (l.Status == LeaveStatusCode.PendingApproval || l.Status == LeaveStatusCode.Scheduled || l.Status == LeaveStatusCode.Taken))
            .Select(l => l.EmpNumber).Distinct().CountAsync(ct);

        var punchedInToday = await db.AttendanceRecords
            .Where(a => a.PunchInUserTime >= today && a.PunchInUserTime < tomorrow)
            .Select(a => a.EmpNumber).Distinct().CountAsync(ct);

        var openVacancies = await db.JobVacancies.CountAsync(v => v.Status, ct);

        var recentRecords = await db.AttendanceRecords.AsNoTracking()
            .OrderByDescending(a => a.PunchInUtcTime).Take(5).ToListAsync(ct);
        var empIds = recentRecords.Select(r => (int)r.EmpNumber).Distinct().ToList();
        var names = await db.Employees.AsNoTracking().Where(e => empIds.Contains(e.EmpNumber))
            .ToDictionaryAsync(e => e.EmpNumber, e => e.FirstName + " " + e.LastName, ct);
        var recent = recentRecords
            .Select(r => AttendanceService.ToSummary(r, names.GetValueOrDefault((int)r.EmpNumber)))
            .ToList();

        var pendingQuery = db.LeaveRequests.AsNoTracking()
            .Include(r => r.LeaveType).Include(r => r.Employee).Include(r => r.Leaves).Include(r => r.Comments)
            .AsQueryable();
        if (db.Database.IsRelational()) pendingQuery = pendingQuery.AsSplitQuery();
        var pendingRequests = await pendingQuery
            .Where(r => r.Leaves.Any(l => l.Status == LeaveStatusCode.PendingApproval))
            .OrderByDescending(r => r.DateApplied)
            .Take(5)
            .ToListAsync(ct);
        var pending = pendingRequests.Select(r => LeaveService.Summarize(r, canApprove: true)).ToList();

        return new DashboardStats(totalEmployees, onLeaveToday, punchedInToday, openVacancies, recent, pending);
    }
}
