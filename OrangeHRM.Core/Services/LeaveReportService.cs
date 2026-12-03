using Microsoft.EntityFrameworkCore;
using OrangeHRM.Data;
using OrangeHRM.Entities;

namespace OrangeHRM.Core.Services;

public record LeaveReportRow(int? EmpNumber, string Name, decimal Entitled, decimal Pending, decimal Scheduled, decimal Taken, decimal Balance);

public class LeaveReportFilter
{
    public int? LocationId { get; set; }
    public int? SubunitId { get; set; }
    public int? JobTitleId { get; set; }
    public bool IncludePast { get; set; }
}

/// <summary>Leave → Reports → Leave Entitlements and Usage Report (per leave type atau per employee).</summary>
public interface ILeaveReportService
{
    /// <summary>Satu leave type, baris per employee dalam scope (null = semua).</summary>
    Task<List<LeaveReportRow>> ByLeaveTypeAsync(long leaveTypeId, LeavePeriod period, LeaveReportFilter filter,
        IReadOnlyCollection<int>? scope, CancellationToken ct = default);

    /// <summary>Satu employee, baris per leave type.</summary>
    Task<List<LeaveReportRow>> ByEmployeeAsync(int empNumber, LeavePeriod period, CancellationToken ct = default);
}

public class LeaveReportService(OrangeHRMContext db, IOrganizationService org, IConfigService config) : ILeaveReportService
{
    public async Task<List<LeaveReportRow>> ByLeaveTypeAsync(long leaveTypeId, LeavePeriod period, LeaveReportFilter filter,
        IReadOnlyCollection<int>? scope, CancellationToken ct = default)
    {
        var q = db.Employees.AsNoTracking().Where(e => e.PurgedAt == null);
        if (!filter.IncludePast) q = q.Where(e => e.TerminationId == null);
        if (scope is not null) q = q.Where(e => scope.Contains(e.EmpNumber));
        if (filter.JobTitleId is int jt) q = q.Where(e => e.JobTitleId == jt);
        if (filter.LocationId is int loc) q = q.Where(e => db.EmpLocations.Any(l => l.EmpNumber == e.EmpNumber && l.LocationId == loc));
        if (filter.SubunitId is int su)
        {
            var tree = await org.GetSubunitTreeAsync(ct);
            var ids = new HashSet<int> { su };
            bool added;
            do
            {
                added = false;
                foreach (var n in tree.Where(n => n.ParentId is int p && ids.Contains(p) && !ids.Contains(n.Id)))
                    added |= ids.Add(n.Id);
            } while (added);
            q = q.Where(e => e.SubunitId != null && ids.Contains(e.SubunitId.Value));
        }

        var employees = await q.OrderBy(e => e.FirstName).ThenBy(e => e.LastName)
            .Select(e => new { e.EmpNumber, Name = e.FirstName + " " + e.LastName, e.TerminationId }).ToListAsync(ct);
        var empIds = employees.Select(e => e.EmpNumber).ToList();
        var (entitled, usage) = await LoadAsync(empIds, new[] { leaveTypeId }, period, ct);
        var includePending = await IncludePendingAsync(ct);

        return employees.Select(e => Row(e.EmpNumber, e.Name + (e.TerminationId != null ? " (Past Employee)" : ""),
            entitled.GetValueOrDefault((e.EmpNumber, leaveTypeId)), usage, e.EmpNumber, leaveTypeId, includePending)).ToList();
    }

    public async Task<List<LeaveReportRow>> ByEmployeeAsync(int empNumber, LeavePeriod period, CancellationToken ct = default)
    {
        var types = await db.LeaveTypes.AsNoTracking().Where(t => !t.Deleted).OrderBy(t => t.Name).ToListAsync(ct);
        var (entitled, usage) = await LoadAsync(new[] { empNumber }, types.Select(t => t.Id).ToList(), period, ct);
        var includePending = await IncludePendingAsync(ct);
        return types.Select(t => Row(null, t.Name, entitled.GetValueOrDefault((empNumber, t.Id)), usage, empNumber, t.Id, includePending)).ToList();
    }

    private async Task<bool> IncludePendingAsync(CancellationToken ct) =>
        (await config.GetAsync("leave.include_pending_leave_in_balance", ct)) != "0";

    private static LeaveReportRow Row(int? empNumber, string name, decimal entitled,
        Dictionary<(int, long), (decimal Pending, decimal Scheduled, decimal Taken)> usage, int emp, long type, bool includePending)
    {
        var u = usage.GetValueOrDefault((emp, type));
        return new LeaveReportRow(empNumber, name, entitled, u.Pending, u.Scheduled, u.Taken,
            entitled - u.Taken - u.Scheduled - (includePending ? u.Pending : 0));
    }

    private async Task<(Dictionary<(int, long), decimal> Entitled, Dictionary<(int, long), (decimal Pending, decimal Scheduled, decimal Taken)> Usage)>
        LoadAsync(IReadOnlyCollection<int> empIds, IReadOnlyCollection<long> typeIds, LeavePeriod period, CancellationToken ct)
    {
        var ent = await db.LeaveEntitlements.AsNoTracking()
            .Where(x => !x.Deleted && empIds.Contains(x.EmpNumber) && typeIds.Contains(x.LeaveTypeId)
                        && x.FromDate <= period.End && (x.ToDate == null || x.ToDate >= period.Start))
            .GroupBy(x => new { x.EmpNumber, x.LeaveTypeId })
            .Select(g => new { g.Key.EmpNumber, g.Key.LeaveTypeId, Days = g.Sum(x => x.NoOfDays) })
            .ToListAsync(ct);

        var leaves = await db.Leaves.AsNoTracking()
            .Where(l => empIds.Contains(l.EmpNumber) && typeIds.Contains(l.LeaveTypeId) && l.Date >= period.Start && l.Date <= period.End
                        && (l.Status == LeaveStatusCode.PendingApproval || l.Status == LeaveStatusCode.Scheduled || l.Status == LeaveStatusCode.Taken))
            .Select(l => new { l.EmpNumber, l.LeaveTypeId, l.Status, l.Date, Days = l.LengthDays ?? 0 })
            .ToListAsync(ct);

        var today = DateTime.Today;
        var usage = leaves.GroupBy(l => (l.EmpNumber, l.LeaveTypeId)).ToDictionary(g => g.Key, g => (
            Pending: g.Where(l => l.Status == LeaveStatusCode.PendingApproval).Sum(l => l.Days),
            Scheduled: g.Where(l => l.Status == LeaveStatusCode.Scheduled && l.Date >= today).Sum(l => l.Days),
            Taken: g.Where(l => l.Status == LeaveStatusCode.Taken || (l.Status == LeaveStatusCode.Scheduled && l.Date < today)).Sum(l => l.Days)));

        return (ent.ToDictionary(x => (x.EmpNumber, x.LeaveTypeId), x => x.Days), usage);
    }
}
