using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using OrangeHRM.Core.Security;
using OrangeHRM.Core.Services;
using OrangeHRM.Entities;

namespace OrangeHRM.Web.Controllers;

/// <summary>Leave → Reports → Leave Entitlements and Usage Report. Admin: semua; Supervisor: bawahan; ESS: diri sendiri.</summary>
public class LeaveReportController(ILeaveReportService reports, ILeavePeriodService periods, ILeaveService leave,
    IEmployeeService employees, IAdminService admin, IOrganizationService org, UserAccess access) : Controller
{
    [RequireScreen("viewLeaveBalanceReport", "viewMyLeaveBalanceReport")]
    public async Task<IActionResult> Index(string? by, long? leaveTypeId, int? empNumber, DateTime? period,
        LeaveReportFilter filter, bool export, CancellationToken ct)
    {
        var canOthers = await access.CanAsync("viewLeaveBalanceReport");
        by = canOthers ? (by == "employee" ? "employee" : "type") : "employee";
        if (!canOthers) empNumber = access.EmpNumber;
        var p = await periods.GetPeriodAsync(period ?? DateTime.Today, ct);

        List<LeaveReportRow>? rows = null;
        string? title = null;
        if (by == "type" && leaveTypeId is long lt)
        {
            rows = await reports.ByLeaveTypeAsync(lt, p, filter, await access.VisibleEmployeesAsync(includeSelf: false), ct);
            title = (await leave.GetActiveLeaveTypesAsync(ct)).FirstOrDefault(t => t.Id == lt)?.Name;
        }
        else if (by == "employee" && empNumber is int emp)
        {
            if (emp != access.EmpNumber && !await access.ManagesAsync(emp)) return Forbid();
            rows = await reports.ByEmployeeAsync(emp, p, ct);
            title = (await employees.GetByIdAsync(emp, ct))?.FullName;
        }

        if (export && rows is not null)
        {
            var first = by == "type" ? "Employee" : "Leave Type";
            var bytes = CsvExport.Build(new[] { first, "Leave Entitlements (Days)", "Leave Pending Approval (Days)", "Leave Scheduled (Days)", "Leave Taken (Days)", "Leave Balance (Days)" },
                rows.Select(r => new[] { r.Name, D(r.Entitled), D(r.Pending), D(r.Scheduled), D(r.Taken), D(r.Balance) }));
            return File(bytes, "text/csv", $"leave_report_{p.Start:yyyyMMdd}.csv");
        }

        ViewBag.By = by;
        ViewBag.CanOthers = canOthers;
        ViewBag.Period = p;
        ViewBag.Title2 = title;
        ViewBag.Filter = filter;
        ViewBag.Periods = (await periods.GetPeriodsAsync(ct)).Select(x => new SelectListItem(x.ToString(), x.Start.ToString("yyyy-MM-dd"), x.Start == p.Start)).ToList();
        ViewBag.LeaveTypes = new SelectList(await leave.GetActiveLeaveTypesAsync(ct), nameof(LeaveType.Id), nameof(LeaveType.Name), leaveTypeId);
        if (canOthers)
        {
            ViewBag.Employees = new SelectList(
                (await employees.GetAllAsync(includePast: true, ct: ct, onlyEmpNumbers: await access.VisibleEmployeesAsync(includeSelf: true)))
                    .Select(x => new { x.EmpNumber, Name = $"{x.FullName} ({x.EmployeeId})" }), "EmpNumber", "Name", empNumber);
            ViewBag.JobTitles = new SelectList(await admin.GetActiveJobTitlesAsync(ct), nameof(JobTitle.Id), nameof(JobTitle.Title), filter.JobTitleId);
            ViewBag.Locations = new SelectList(await admin.GetAllLocationsAsync(ct), nameof(Location.Id), nameof(Location.Name), filter.LocationId);
            ViewBag.Subunits = new SelectList((await org.GetSubunitTreeAsync(ct)).Select(n => new { n.Id, Name = new string(' ', n.Level * 3) + n.Name }), "Id", "Name", filter.SubunitId);
        }
        return View(rows);
    }

    private static string D(decimal d) => d.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture);
}
