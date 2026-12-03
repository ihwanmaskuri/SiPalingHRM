using System.Globalization;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using OrangeHRM.Data;
using OrangeHRM.Entities;

namespace OrangeHRM.Core.Services;

/// <summary>Satu baris timesheet: project + activity, jam per hari (index 0 = hari pertama periode).</summary>
public class TimesheetRow
{
    public int ProjectId { get; set; }
    public int ActivityId { get; set; }
    public string? ProjectName { get; set; }
    public string? ActivityName { get; set; }
    public decimal?[] Hours { get; set; } = new decimal?[7];
    public string?[] Comments { get; set; } = new string?[7];
    public decimal Total => Hours.Sum(h => h ?? 0);
}

public record TimesheetActionInfo(string? Action, string? Comment, DateTime Date, string? PerformedBy);

public record TimesheetView(long Id, int EmpNumber, string EmployeeName, string State, DateTime StartDate, DateTime EndDate,
    IReadOnlyList<DateTime> Days, IReadOnlyList<TimesheetRow> Rows, IReadOnlyList<decimal> DayTotals, decimal Total,
    IReadOnlyList<TimesheetActionInfo> Actions)
{
    public bool CanModify => State is Timesheet.NotSubmitted or Timesheet.Rejected or Timesheet.Submitted;
    public bool CanSubmit => State is Timesheet.NotSubmitted or Timesheet.Rejected;
    public bool CanApproveOrReject => State == Timesheet.Submitted;
    public bool CanReset => State == Timesheet.Approved;
}

public record TimesheetListItem(long Id, int EmpNumber, string EmployeeName, DateTime StartDate, DateTime EndDate, string State, decimal TotalHours);

public record ActivityOption(int ProjectId, int ActivityId, string Label);

/// <summary>
/// Time → Timesheets. Alur state mengikuti ohrm_workflow_state_machine (workflow 0):
/// NOT SUBMITTED -submit-> SUBMITTED -approve/reject-> APPROVED/REJECTED; REJECTED -submit-> SUBMITTED;
/// APPROVED -reset (Admin)-> SUBMITTED. Durasi disimpan dalam detik (ohrm_timesheet_item.duration).
/// </summary>
public interface ITimesheetService
{
    Task<(DateTime Start, DateTime End)> GetPeriodAsync(DateTime date, CancellationToken ct = default);
    /// <summary>Timesheet employee untuk minggu yang memuat tanggal; dibuat (NOT SUBMITTED) bila belum ada.</summary>
    Task<TimesheetView> GetOrCreateAsync(int empNumber, DateTime date, CancellationToken ct = default);
    Task<TimesheetView?> GetAsync(long id, CancellationToken ct = default);
    Task<int?> GetOwnerAsync(long id, CancellationToken ct = default);
    Task<List<ActivityOption>> GetActivityOptionsAsync(CancellationToken ct = default);

    Task SaveRowsAsync(long id, IReadOnlyList<TimesheetRow> rows, CancellationToken ct = default);
    Task SubmitAsync(long id, int? userId, string? comment, CancellationToken ct = default);
    Task ApproveAsync(long id, int? userId, string? comment, CancellationToken ct = default);
    Task RejectAsync(long id, int? userId, string? comment, CancellationToken ct = default);
    Task ResetAsync(long id, int? userId, string? comment, CancellationToken ct = default);

    /// <param name="empNumbers">null = semua employee.</param>
    Task<List<TimesheetListItem>> ListAsync(IReadOnlyCollection<int>? empNumbers, string? state, DateTime? from, DateTime? to, CancellationToken ct = default);
}

public class TimesheetService(OrangeHRMContext db, IConfigService config, INotificationService? notify = null) : ITimesheetService
{
    public const decimal MaxHoursPerDay = 24m;

    public async Task<(DateTime Start, DateTime End)> GetPeriodAsync(DateTime date, CancellationToken ct = default)
    {
        // <TimesheetPeriod><PeriodType>Weekly</PeriodType>...<StartDate>1</StartDate> (1 = Senin ... 7 = Minggu)
        var xml = await config.GetAsync("timesheet_period_and_start_date", ct);
        var startDay = xml is not null && Regex.Match(xml, @"<StartDate>(\d)</StartDate>") is { Success: true } m ? int.Parse(m.Groups[1].Value) : 1;
        return WeekOf(date, startDay);
    }

    public static (DateTime Start, DateTime End) WeekOf(DateTime date, int startDay)
    {
        var dow = date.DayOfWeek == DayOfWeek.Sunday ? 7 : (int)date.DayOfWeek; // ISO: Senin=1
        var start = date.Date.AddDays(-((dow - startDay + 7) % 7));
        return (start, start.AddDays(6));
    }

    public async Task<TimesheetView> GetOrCreateAsync(int empNumber, DateTime date, CancellationToken ct = default)
    {
        var (start, end) = await GetPeriodAsync(date, ct);
        if (!await db.Employees.AnyAsync(e => e.EmpNumber == empNumber && e.PurgedAt == null, ct)) throw new BusinessRuleException("Employee tidak ditemukan.");
        long emp = empNumber;
        var ts = await db.Timesheets.FirstOrDefaultAsync(t => t.EmpNumber == emp && t.StartDate == start, ct);
        if (ts is null)
        {
            ts = new Timesheet { EmpNumber = empNumber, StartDate = start, EndDate = end, State = Timesheet.NotSubmitted };
            db.Timesheets.Add(ts);
            await db.SaveChangesAsync(ct);
        }
        return (await GetAsync(ts.Id, ct))!;
    }

    public async Task<int?> GetOwnerAsync(long id, CancellationToken ct = default) =>
        await db.Timesheets.Where(t => t.Id == id).Select(t => (int?)t.EmpNumber).FirstOrDefaultAsync(ct);

    public async Task<TimesheetView?> GetAsync(long id, CancellationToken ct = default)
    {
        var ts = await db.Timesheets.AsNoTracking().Include(t => t.Items).Include(t => t.Actions).FirstOrDefaultAsync(t => t.Id == id, ct);
        if (ts is null) return null;

        var emp = await db.Employees.AsNoTracking().Where(e => e.EmpNumber == ts.EmpNumber).Select(e => e.FirstName + " " + e.LastName).FirstOrDefaultAsync(ct);
        var projectIds = ts.Items.Select(i => (int)i.ProjectId).Distinct().ToList();
        var activityIds = ts.Items.Select(i => (int)i.ActivityId).Distinct().ToList();
        var projects = await db.Projects.AsNoTracking().Include(p => p.Customer).Where(p => projectIds.Contains(p.Id))
            .ToDictionaryAsync(p => p.Id, p => $"{p.Customer!.Name} - {p.Name}", ct);
        var activities = await db.ProjectActivities.AsNoTracking().Where(a => activityIds.Contains(a.Id)).ToDictionaryAsync(a => a.Id, a => a.Name ?? "", ct);

        var days = Enumerable.Range(0, (ts.EndDate - ts.StartDate).Days + 1).Select(i => ts.StartDate.AddDays(i)).ToList();
        var rows = ts.Items.GroupBy(i => (P: (int)i.ProjectId, A: (int)i.ActivityId)).Select(g =>
        {
            var row = new TimesheetRow
            {
                ProjectId = g.Key.P, ActivityId = g.Key.A,
                ProjectName = projects.GetValueOrDefault(g.Key.P), ActivityName = activities.GetValueOrDefault(g.Key.A),
                Hours = new decimal?[days.Count], Comments = new string?[days.Count],
            };
            foreach (var item in g)
            {
                var idx = (item.Date.Date - ts.StartDate).Days;
                if (idx < 0 || idx >= days.Count) continue;
                row.Hours[idx] = (row.Hours[idx] ?? 0) + Math.Round((item.Duration ?? 0) / 3600m, 2);
                row.Comments[idx] = item.Comment;
            }
            return row;
        }).OrderBy(r => r.ProjectName).ThenBy(r => r.ActivityName).ToList();

        var dayTotals = days.Select((_, i) => rows.Sum(r => r.Hours[i] ?? 0)).ToList();

        var userIds = ts.Actions.Where(a => a.PerformedBy != null).Select(a => a.PerformedBy!.Value).Distinct().ToList();
        var users = await db.Users.AsNoTracking().Include(u => u.Employee).Where(u => userIds.Contains(u.Id))
            .ToDictionaryAsync(u => u.Id, u => u.Employee != null ? u.Employee.FirstName + " " + u.Employee.LastName : u.UserName, ct);
        var actions = ts.Actions.OrderBy(a => a.DateTime).ThenBy(a => a.Id)
            .Select(a => new TimesheetActionInfo(a.Action, a.Comment, a.DateTime, a.PerformedBy is int u ? users.GetValueOrDefault(u) : null)).ToList();

        return new TimesheetView(ts.Id, (int)ts.EmpNumber, emp ?? $"#{ts.EmpNumber}", ts.State, ts.StartDate, ts.EndDate, days, rows,
            dayTotals, dayTotals.Sum(), actions);
    }

    public async Task<List<ActivityOption>> GetActivityOptionsAsync(CancellationToken ct = default)
    {
        var rows = await (from a in db.ProjectActivities.AsNoTracking()
                          join p in db.Projects.AsNoTracking() on a.ProjectId equals p.Id
                          join c in db.Customers.AsNoTracking() on p.CustomerId equals c.Id
                          where a.IsDeleted != true && p.IsDeleted != true && c.IsDeleted != true
                          select new { a.ProjectId, ActivityId = a.Id, Customer = c.Name, Project = p.Name, Activity = a.Name })
            .ToListAsync(ct);
        return rows.OrderBy(r => r.Customer).ThenBy(r => r.Project).ThenBy(r => r.Activity)
            .Select(r => new ActivityOption(r.ProjectId, r.ActivityId, $"{r.Customer} - {r.Project} : {r.Activity}")).ToList();
    }

    public async Task SaveRowsAsync(long id, IReadOnlyList<TimesheetRow> rows, CancellationToken ct = default)
    {
        var ts = await db.Timesheets.Include(t => t.Items).FirstOrDefaultAsync(t => t.Id == id, ct)
                 ?? throw new BusinessRuleException("Timesheet tidak ditemukan.");
        if (ts.State is not (Timesheet.NotSubmitted or Timesheet.Rejected or Timesheet.Submitted))
            throw new BusinessRuleException($"Timesheet berstatus {ts.State} tidak bisa diubah.");

        var days = (ts.EndDate - ts.StartDate).Days + 1;
        var clean = rows.Where(r => r.ProjectId > 0 && r.ActivityId > 0 && r.Hours.Any(h => h is > 0m)).ToList();
        if (clean.GroupBy(r => (r.ProjectId, r.ActivityId)).Any(g => g.Count() > 1))
            throw new BusinessRuleException("Project & activity yang sama tidak boleh muncul di dua baris.");

        var valid = (await GetActivityOptionsAsync(ct)).Select(o => (o.ProjectId, o.ActivityId)).ToHashSet();
        foreach (var r in clean)
        {
            if (!valid.Contains((r.ProjectId, r.ActivityId)))
            {
                // activity yang sudah tersimpan sebelumnya boleh tetap ada walau project/activity kini dihapus
                if (!ts.Items.Any(i => i.ProjectId == r.ProjectId && i.ActivityId == r.ActivityId))
                    throw new BusinessRuleException("Project/activity tidak valid atau sudah dihapus.");
            }
            if (r.Hours.Length < days) throw new BusinessRuleException("Data jam tidak lengkap.");
            if (r.Hours.Any(h => h is < 0m or > MaxHoursPerDay)) throw new BusinessRuleException("Jam per sel harus antara 0 dan 24.");
        }
        for (var d = 0; d < days; d++)
        {
            var total = clean.Sum(r => r.Hours[d] ?? 0);
            if (total > MaxHoursPerDay) throw new BusinessRuleException($"Total jam pada {ts.StartDate.AddDays(d):yyyy-MM-dd} melebihi 24 jam.");
        }

        // komentar lama dipertahankan bila baris tidak mengirim komentar baru
        var oldComments = ts.Items.Where(i => i.Comment != null)
            .GroupBy(i => (P: (int)i.ProjectId, A: (int)i.ActivityId, D: i.Date.Date))
            .ToDictionary(g => g.Key, g => g.First().Comment);
        db.TimesheetItems.RemoveRange(ts.Items);
        foreach (var r in clean)
            for (var d = 0; d < days; d++)
            {
                if (r.Hours[d] is not decimal h || h <= 0) continue;
                db.TimesheetItems.Add(new TimesheetItem
                {
                    TimesheetId = ts.Id, Date = ts.StartDate.AddDays(d), Duration = (long)Math.Round(h * 3600m),
                    ProjectId = r.ProjectId, ActivityId = r.ActivityId, EmpNumber = ts.EmpNumber,
                    Comment = (r.Comments.Length > d ? Trim(r.Comments[d], 2000) : null)
                              ?? oldComments.GetValueOrDefault((r.ProjectId, r.ActivityId, ts.StartDate.AddDays(d))),
                });
            }
        await db.SaveChangesAsync(ct);
    }

    public Task SubmitAsync(long id, int? userId, string? comment, CancellationToken ct = default) =>
        TransitionAsync(id, new[] { Timesheet.NotSubmitted, Timesheet.Rejected }, Timesheet.Submitted, "SUBMITTED", userId, comment, requireItems: true, ct);

    public Task ApproveAsync(long id, int? userId, string? comment, CancellationToken ct = default) =>
        TransitionAsync(id, new[] { Timesheet.Submitted }, Timesheet.Approved, "APPROVED", userId, comment, requireItems: false, ct);

    public Task RejectAsync(long id, int? userId, string? comment, CancellationToken ct = default) =>
        TransitionAsync(id, new[] { Timesheet.Submitted }, Timesheet.Rejected, "REJECTED", userId, comment, requireItems: false, ct);

    public Task ResetAsync(long id, int? userId, string? comment, CancellationToken ct = default) =>
        TransitionAsync(id, new[] { Timesheet.Approved }, Timesheet.Submitted, "RESET", userId, comment, requireItems: false, ct);

    private async Task TransitionAsync(long id, string[] from, string to, string action, int? userId, string? comment, bool requireItems, CancellationToken ct)
    {
        var ts = await db.Timesheets.Include(t => t.Items).FirstOrDefaultAsync(t => t.Id == id, ct)
                 ?? throw new BusinessRuleException("Timesheet tidak ditemukan.");
        if (!from.Contains(ts.State)) throw new BusinessRuleException($"Aksi {action} tidak bisa dilakukan pada timesheet berstatus {ts.State}.");
        if (requireItems && ts.Items.Count == 0) throw new BusinessRuleException("Timesheet masih kosong.");
        if (action == "REJECTED" && string.IsNullOrWhiteSpace(comment)) throw new BusinessRuleException("Alasan penolakan wajib diisi.");

        ts.State = to;
        ts.Actions.Add(new TimesheetActionLog { Action = action, Comment = Trim(comment, 255), DateTime = DateTime.Today, PerformedBy = userId });
        await db.SaveChangesAsync(ct);
        if (notify is not null) await notify.TimesheetAsync(action, ts.Id, comment, ct);
    }

    public async Task<List<TimesheetListItem>> ListAsync(IReadOnlyCollection<int>? empNumbers, string? state, DateTime? from, DateTime? to, CancellationToken ct = default)
    {
        var q = db.Timesheets.AsNoTracking().AsQueryable();
        if (empNumbers is not null)
        {
            var ids = empNumbers.Select(e => (long)e).ToList();
            q = q.Where(t => ids.Contains(t.EmpNumber));
        }
        if (!string.IsNullOrWhiteSpace(state)) q = q.Where(t => t.State == state);
        if (from.HasValue) q = q.Where(t => t.EndDate >= from.Value.Date);
        if (to.HasValue) q = q.Where(t => t.StartDate <= to.Value.Date);

        var list = await q.OrderByDescending(t => t.StartDate).Take(500)
            .Select(t => new { t.Id, t.EmpNumber, t.StartDate, t.EndDate, t.State, Seconds = t.Items.Sum(i => i.Duration ?? 0) })
            .ToListAsync(ct);
        var empIds = list.Select(t => (int)t.EmpNumber).Distinct().ToList();
        var names = await db.Employees.AsNoTracking().Where(e => empIds.Contains(e.EmpNumber))
            .ToDictionaryAsync(e => e.EmpNumber, e => e.FirstName + " " + e.LastName, ct);
        return list.Select(t => new TimesheetListItem(t.Id, (int)t.EmpNumber, names.GetValueOrDefault((int)t.EmpNumber) ?? $"#{t.EmpNumber}",
            t.StartDate, t.EndDate, t.State, Math.Round(t.Seconds / 3600m, 2))).ToList();
    }

    private static string? Trim(string? s, int max) =>
        string.IsNullOrWhiteSpace(s) ? null : (s.Trim().Length > max ? s.Trim()[..max] : s.Trim());
}
