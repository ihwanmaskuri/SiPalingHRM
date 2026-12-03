using Microsoft.AspNetCore.Mvc;
using OrangeHRM.Core.Security;
using OrangeHRM.Core.Services;

namespace OrangeHRM.Api.Controllers;

/// <summary>Time → Reports (jam dalam desimal).</summary>
[ApiController]
[Route("api/time/reports")]
public class TimeReportController(ITimeReportService reports, ITimeProjectService projects, UserAccess access) : ControllerBase
{
    /// <summary>Project Report: total jam per activity.</summary>
    [HttpGet("project/{projectId:int}"), RequireScreen("displayProjectReportCriteria")]
    public async Task<ActionResult<List<TimeReportRow>>> Project(int projectId, [FromQuery] TimeReportFilter filter, CancellationToken ct) =>
        await CanProjectAsync(projectId, ct) ? await reports.ProjectAsync(projectId, filter, ct) : Forbid();

    /// <summary>Project Activity Details: total jam per employee.</summary>
    [HttpGet("project/{projectId:int}/activity/{activityId:int}"), RequireScreen("displayProjectActivityDetailsReport")]
    public async Task<ActionResult<List<TimeReportRow>>> Activity(int projectId, int activityId, [FromQuery] TimeReportFilter filter, CancellationToken ct) =>
        await CanProjectAsync(projectId, ct) ? await reports.ActivityDetailsAsync(projectId, activityId, filter, ct) : Forbid();

    /// <summary>Employee Report: total jam per project/activity.</summary>
    [HttpGet("employee/{empNumber:int}"), RequireScreen("displayEmployeeReportCriteria")]
    public async Task<ActionResult<List<EmployeeTimeRow>>> Employee(int empNumber, int? projectId, int? activityId, [FromQuery] TimeReportFilter filter, CancellationToken ct) =>
        await access.ManagesAsync(empNumber) ? await reports.EmployeeAsync(empNumber, projectId, activityId, filter, ct) : Forbid();

    private async Task<bool> CanProjectAsync(int projectId, CancellationToken ct) =>
        access.IsAdmin || (access.EmpNumber is int e && await projects.IsProjectAdminAsync(projectId, e, ct));
}
