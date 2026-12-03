using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using OrangeHRM.Core.Models;
using OrangeHRM.Core.Security;
using OrangeHRM.Core.Services;
using OrangeHRM.Entities;

namespace OrangeHRM.Api.Controllers;

[ApiController]
[Route("api/attendance")]
public class AttendanceController(IAttendanceService attendance, UserAccess access) : ControllerBase
{
    public record PunchRequest(string? Note);

    [HttpGet("latest"), RequireScreen("viewMyAttendanceRecord", "punchIn")]
    public async Task<ActionResult<AttendanceRecord?>> Latest(CancellationToken ct)
    {
        if (access.EmpNumber is not int emp) return Forbid();
        return await attendance.GetLatestRecordAsync(emp, ct);
    }

    /// <summary>Riwayat absensi. all=true: data employee lain (Admin semua, Supervisor bawahan).</summary>
    [HttpGet("records"), RequireScreen("viewMyAttendanceRecord", "viewAttendanceRecord")]
    public async Task<ActionResult<List<AttendanceSummary>>> Records(DateTime? from, DateTime? to, bool all = false, CancellationToken ct = default)
    {
        IReadOnlyCollection<int>? scope;
        if (all)
        {
            if (!await access.CanAsync("viewAttendanceRecord")) return Forbid();
            scope = await access.VisibleEmployeesAsync(includeSelf: true);
        }
        else if (access.EmpNumber is int me) scope = new[] { me };
        else return Forbid();

        return await attendance.GetRecordsAsync(scope, from ?? DateTime.Today.AddDays(-6), to ?? DateTime.Today, ct);
    }

    [HttpPost("punchin"), RequireScreen("punchIn")]
    public async Task<ActionResult<AttendanceRecord>> PunchIn([FromBody(EmptyBodyBehavior = EmptyBodyBehavior.Allow)] PunchRequest? request, CancellationToken ct)
    {
        if (access.EmpNumber is not int emp) return Forbid();
        return await attendance.PunchInAsync(emp, request?.Note, ct);
    }

    [HttpPost("punchout"), RequireScreen("punchIn", "punchOut")]
    public async Task<ActionResult<AttendanceRecord>> PunchOut([FromBody(EmptyBodyBehavior = EmptyBodyBehavior.Allow)] PunchRequest? request, CancellationToken ct)
    {
        if (access.EmpNumber is not int emp) return Forbid();
        return await attendance.PunchOutAsync(emp, request?.Note, ct);
    }
}
