using System.Globalization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using OrangeHRM.Core.Security;
using OrangeHRM.Core.Services;

namespace OrangeHRM.Web.Controllers;

/// <summary>
/// Time → Reports. Project Report &amp; Activity Details: Admin (semua project) / ProjectAdmin (project-nya).
/// Employee Report: Admin (semua) / Supervisor (bawahan).
/// </summary>
public class TimeReportController(ITimeReportService reports, ITimeProjectService projects, IEmployeeService employees, UserAccess access) : Controller
{
    [RequireScreen("displayProjectReportCriteria")]
    public async Task<IActionResult> Project(int? projectId, TimeReportFilter filter, bool export, CancellationToken ct)
    {
        var list = await projects.GetProjectsAsync(onlyAdminOf: access.IsAdmin ? null : access.EmpNumber ?? -1, ct: ct);
        List<TimeReportRow>? rows = null;
        if (projectId is int pid)
        {
            if (!await CanProjectAsync(pid, ct)) return Forbid();
            rows = await reports.ProjectAsync(pid, filter, ct);
            if (export)
                return Csv(new[] { "Activity Name", "Time (Hours)" }, rows.Select(r => new[] { r.Name, H(r.Hours) }), $"project_report_{pid}");
        }
        ViewBag.Projects = new SelectList(list.Select(p => new { p.Id, Name = $"{p.CustomerName} - {p.Name}" }), "Id", "Name", projectId);
        ViewBag.ProjectId = projectId;
        ViewBag.ProjectName = list.FirstOrDefault(p => p.Id == projectId) is { } sel ? $"{sel.CustomerName} - {sel.Name}" : null;
        ViewBag.Filter = filter;
        return View(rows);
    }

    [RequireScreen("displayProjectActivityDetailsReport")]
    public async Task<IActionResult> Activity(int projectId, int activityId, TimeReportFilter filter, bool export, CancellationToken ct)
    {
        if (!await CanProjectAsync(projectId, ct)) return Forbid();
        var rows = await reports.ActivityDetailsAsync(projectId, activityId, filter, ct);
        if (export)
            return Csv(new[] { "Employee Name", "Time (Hours)" }, rows.Select(r => new[] { r.Name, H(r.Hours) }), $"activity_report_{activityId}");
        var project = await projects.GetProjectAsync(projectId, ct);
        ViewBag.ProjectName = project is null ? $"#{projectId}" : $"{project.Customer?.Name} - {project.Name}";
        ViewBag.ActivityName = (await projects.GetActivitiesAsync(projectId, ct)).FirstOrDefault(a => a.Id == activityId)?.Name ?? $"#{activityId}";
        ViewBag.ProjectId = projectId;
        ViewBag.ActivityId = activityId;
        ViewBag.Filter = filter;
        return View(rows);
    }

    [RequireScreen("displayEmployeeReportCriteria")]
    public async Task<IActionResult> Employee(int? empNumber, int? projectId, int? activityId, TimeReportFilter filter, bool export, CancellationToken ct)
    {
        List<EmployeeTimeRow>? rows = null;
        if (empNumber is int emp)
        {
            if (!await access.ManagesAsync(emp)) return Forbid();
            rows = await reports.EmployeeAsync(emp, projectId, activityId, filter, ct);
            if (export)
                return Csv(new[] { "Project Name", "Activity Name", "Time (Hours)" },
                    rows.Select(r => new[] { r.ProjectName, r.ActivityName, H(r.Hours) }), $"employee_report_{emp}");
        }
        var scope = await access.VisibleEmployeesAsync(includeSelf: false);
        ViewBag.Employees = new SelectList((await employees.GetAllAsync(includePast: true, ct: ct, onlyEmpNumbers: scope))
            .Select(e => new { e.EmpNumber, Name = $"{e.FullName} ({e.EmployeeId})" }), "EmpNumber", "Name", empNumber);
        ViewBag.Projects = new SelectList((await projects.GetProjectsAsync(ct: ct)).Select(p => new { p.Id, Name = $"{p.CustomerName} - {p.Name}" }), "Id", "Name", projectId);
        ViewBag.Activities = projectId is int p2
            ? new SelectList(await projects.GetActivitiesAsync(p2, ct), "Id", "Name", activityId)
            : new SelectList(Array.Empty<object>());
        ViewBag.EmpNumber = empNumber;
        ViewBag.Filter = filter;
        return View(rows);
    }

    private async Task<bool> CanProjectAsync(int projectId, CancellationToken ct) =>
        access.IsAdmin || (access.EmpNumber is int e && await projects.IsProjectAdminAsync(projectId, e, ct));

    private FileContentResult Csv(string[] header, IEnumerable<string?[]> rows, string name) =>
        File(CsvExport.Build(header, rows), "text/csv", $"{name}_{DateTime.Today:yyyyMMdd}.csv");

    private static string H(decimal h) => h.ToString("0.00", CultureInfo.InvariantCulture);
}
