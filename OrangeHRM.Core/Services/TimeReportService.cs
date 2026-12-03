using Microsoft.EntityFrameworkCore;
using OrangeHRM.Data;
using OrangeHRM.Entities;

namespace OrangeHRM.Core.Services;

/// <summary>Filter umum laporan Time. ApprovedOnly = hanya timesheet berstatus APPROVED.</summary>
public class TimeReportFilter
{
    public DateTime? From { get; set; }
    public DateTime? To { get; set; }
    public bool ApprovedOnly { get; set; }
}

public record TimeReportRow(int Id, string Name, decimal Hours);
public record EmployeeTimeRow(int ProjectId, string ProjectName, int ActivityId, string ActivityName, decimal Hours);

public interface ITimeReportService
{
    /// <summary>Project Report: total jam per activity pada satu project.</summary>
    Task<List<TimeReportRow>> ProjectAsync(int projectId, TimeReportFilter filter, CancellationToken ct = default);
    /// <summary>Project Activity Details: total jam per employee pada satu activity.</summary>
    Task<List<TimeReportRow>> ActivityDetailsAsync(int projectId, int activityId, TimeReportFilter filter, CancellationToken ct = default);
    /// <summary>Employee Report: total jam per project/activity untuk satu employee.</summary>
    Task<List<EmployeeTimeRow>> EmployeeAsync(int empNumber, int? projectId, int? activityId, TimeReportFilter filter, CancellationToken ct = default);
}

public class TimeReportService(OrangeHRMContext db) : ITimeReportService
{
    private IQueryable<TimesheetItem> Items(TimeReportFilter f)
    {
        var q = from i in db.TimesheetItems.AsNoTracking()
                join t in db.Timesheets.AsNoTracking() on i.TimesheetId equals t.Id
                where !f.ApprovedOnly || t.State == Timesheet.Approved
                select i;
        if (f.From is DateTime from) q = q.Where(i => i.Date >= from.Date);
        if (f.To is DateTime to) q = q.Where(i => i.Date <= to.Date);
        return q;
    }

    private static decimal Hours(long seconds) => Math.Round(seconds / 3600m, 2);

    public async Task<List<TimeReportRow>> ProjectAsync(int projectId, TimeReportFilter filter, CancellationToken ct = default)
    {
        long pid = projectId;
        var sums = await Items(filter).Where(i => i.ProjectId == pid)
            .GroupBy(i => i.ActivityId).Select(g => new { Id = g.Key, Seconds = g.Sum(i => i.Duration ?? 0) }).ToListAsync(ct);
        var names = await db.ProjectActivities.AsNoTracking().Where(a => a.ProjectId == projectId)
            .ToDictionaryAsync(a => a.Id, a => (a.Name ?? "") + (a.IsDeleted == true ? " (Deleted)" : ""), ct);
        return sums.Select(s => new TimeReportRow((int)s.Id, names.GetValueOrDefault((int)s.Id) ?? $"#{s.Id}", Hours(s.Seconds)))
            .OrderBy(r => r.Name).ToList();
    }

    public async Task<List<TimeReportRow>> ActivityDetailsAsync(int projectId, int activityId, TimeReportFilter filter, CancellationToken ct = default)
    {
        long pid = projectId, aid = activityId;
        var sums = await Items(filter).Where(i => i.ProjectId == pid && i.ActivityId == aid)
            .GroupBy(i => i.EmpNumber).Select(g => new { Id = g.Key, Seconds = g.Sum(i => i.Duration ?? 0) }).ToListAsync(ct);
        var ids = sums.Select(s => (int)s.Id).ToList();
        var names = await db.Employees.AsNoTracking().Where(e => ids.Contains(e.EmpNumber))
            .ToDictionaryAsync(e => e.EmpNumber, e => e.FirstName + " " + e.LastName + (e.TerminationId != null ? " (Past Employee)" : ""), ct);
        return sums.Select(s => new TimeReportRow((int)s.Id, names.GetValueOrDefault((int)s.Id) ?? $"#{s.Id}", Hours(s.Seconds)))
            .OrderBy(r => r.Name).ToList();
    }

    public async Task<List<EmployeeTimeRow>> EmployeeAsync(int empNumber, int? projectId, int? activityId, TimeReportFilter filter, CancellationToken ct = default)
    {
        long emp = empNumber;
        var q = Items(filter).Where(i => i.EmpNumber == emp);
        if (projectId is int p) { long pid = p; q = q.Where(i => i.ProjectId == pid); }
        if (activityId is int a) { long aid = a; q = q.Where(i => i.ActivityId == aid); }
        var sums = await q.GroupBy(i => new { i.ProjectId, i.ActivityId })
            .Select(g => new { g.Key.ProjectId, g.Key.ActivityId, Seconds = g.Sum(i => i.Duration ?? 0) }).ToListAsync(ct);

        var pids = sums.Select(s => (int)s.ProjectId).Distinct().ToList();
        var aids = sums.Select(s => (int)s.ActivityId).Distinct().ToList();
        var projects = await db.Projects.AsNoTracking().Include(x => x.Customer).Where(x => pids.Contains(x.Id))
            .ToDictionaryAsync(x => x.Id, x => $"{x.Customer!.Name} - {x.Name}" + (x.IsDeleted == true ? " (Deleted)" : ""), ct);
        var activities = await db.ProjectActivities.AsNoTracking().Where(x => aids.Contains(x.Id))
            .ToDictionaryAsync(x => x.Id, x => (x.Name ?? "") + (x.IsDeleted == true ? " (Deleted)" : ""), ct);

        return sums.Select(s => new EmployeeTimeRow((int)s.ProjectId, projects.GetValueOrDefault((int)s.ProjectId) ?? $"#{s.ProjectId}",
                (int)s.ActivityId, activities.GetValueOrDefault((int)s.ActivityId) ?? $"#{s.ActivityId}", Hours(s.Seconds)))
            .OrderBy(r => r.ProjectName).ThenBy(r => r.ActivityName).ToList();
    }
}
