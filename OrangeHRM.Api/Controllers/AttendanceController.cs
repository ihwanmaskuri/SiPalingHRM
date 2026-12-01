using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using OrangeHRM.Api.Infrastructure;
using OrangeHRM.Core.Models;
using OrangeHRM.Core.Services;
using OrangeHRM.Entities;

namespace OrangeHRM.Api.Controllers;

[ApiController]
[Route("api/attendance")]
public class AttendanceController(IAttendanceService attendance) : ControllerBase
{
    public record PunchRequest(string? Note);

    [HttpGet("latest")]
    public async Task<ActionResult<AttendanceRecord?>> Latest(CancellationToken ct)
    {
        var emp = User.GetEmpNumber();
        if (emp is null) return Forbid();
        return await attendance.GetLatestRecordAsync(emp.Value, ct);
    }

    /// <summary>Riwayat absensi. Admin boleh all=true untuk semua employee.</summary>
    [HttpGet("records")]
    public async Task<ActionResult<List<AttendanceSummary>>> Records(DateTime? from, DateTime? to, bool all = false, CancellationToken ct = default)
    {
        var emp = User.GetEmpNumber();
        var showAll = all && User.IsAdmin();
        if (emp is null && !showAll) return Forbid();
        return await attendance.GetRecordsAsync(showAll ? null : emp,
            from ?? DateTime.Today.AddDays(-6), to ?? DateTime.Today, ct);
    }

    [HttpPost("punchin")]
    public async Task<ActionResult<AttendanceRecord>> PunchIn([FromBody(EmptyBodyBehavior = EmptyBodyBehavior.Allow)] PunchRequest? request, CancellationToken ct)
    {
        var emp = User.GetEmpNumber();
        if (emp is null) return Forbid();
        return await attendance.PunchInAsync(emp.Value, request?.Note, ct);
    }

    [HttpPost("punchout")]
    public async Task<ActionResult<AttendanceRecord>> PunchOut([FromBody(EmptyBodyBehavior = EmptyBodyBehavior.Allow)] PunchRequest? request, CancellationToken ct)
    {
        var emp = User.GetEmpNumber();
        if (emp is null) return Forbid();
        return await attendance.PunchOutAsync(emp.Value, request?.Note, ct);
    }
}
