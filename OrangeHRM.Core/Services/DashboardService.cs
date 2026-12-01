using Microsoft.EntityFrameworkCore;
using OrangeHRM.Core.Models;
using OrangeHRM.Data;
using OrangeHRM.Entities;

namespace OrangeHRM.Core.Services;

public interface IDashboardService
{
    Task<DashboardStats> GetStatsAsync(CancellationToken ct = default);
}

public class DashboardService(OrangeHRMContext db) : IDashboardService
{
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
