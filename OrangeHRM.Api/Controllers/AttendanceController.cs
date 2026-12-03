using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using OrangeHRM.Core.Models;
using OrangeHRM.Core.Security;
using OrangeHRM.Core.Services;
using OrangeHRM.Entities;

namespace OrangeHRM.Api.Controllers;

[ApiController]
[Route("api/attendance")]
public class AttendanceController(IAttendanceService attendance, IAttendanceConfigService config, UserAccess access) : ControllerBase
{
    /// <param name="Note">Catatan punch (opsional).</param>
    /// <param name="At">Waktu lokal; hanya dipakai bila konfigurasi "Employee can change current time" aktif.</param>
    public record PunchRequest(string? Note, DateTime? At = null);
    public record UpdateRecordRequest(DateTime PunchIn, string? PunchInNote, DateTime? PunchOut, string? PunchOutNote);
    public record ProxyRequest(int EmpNumber, DateTime At, string? Note);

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
        return await attendance.PunchInAsync(emp, request?.Note, await AllowedTimeAsync(request?.At, ct), ct);
    }

    [HttpPost("punchout"), RequireScreen("punchIn", "punchOut")]
    public async Task<ActionResult<AttendanceRecord>> PunchOut([FromBody(EmptyBodyBehavior = EmptyBodyBehavior.Allow)] PunchRequest? request, CancellationToken ct)
    {
        if (access.EmpNumber is not int emp) return Forbid();
        return await attendance.PunchOutAsync(emp, request?.Note, await AllowedTimeAsync(request?.At, ct), ct);
    }

    [HttpGet("records/{id:long}"), RequireScreen("viewMyAttendanceRecord", "viewAttendanceRecord")]
    public async Task<ActionResult<AttendanceRecord>> Record(long id, CancellationToken ct)
    {
        var rec = await attendance.GetRecordAsync(id, ct);
        if (rec is null) return NotFound();
        return rec.EmpNumber == access.EmpNumber || await access.ManagesAsync((int)rec.EmpNumber) ? rec : Forbid();
    }

    [HttpPut("records/{id:long}"), RequireScreen("editAttendanceRecord", "editEmployeeAttendanceRecord")]
    public async Task<ActionResult<AttendanceRecord>> UpdateRecord(long id, UpdateRecordRequest r, CancellationToken ct)
    {
        var rec = await attendance.GetRecordAsync(id, ct);
        if (rec is null) return NotFound();
        if (!await CanModifyAsync((int)rec.EmpNumber, await config.GetAsync(ct))) return Forbid();
        return await attendance.UpdateRecordAsync(id, r.PunchIn, r.PunchInNote, r.PunchOut, r.PunchOutNote, ct);
    }

    /// <summary>Hapus beberapa record sekaligus: DELETE /api/attendance/records?ids=1&amp;ids=2</summary>
    [HttpDelete("records"), RequireScreen("editAttendanceRecord", "editEmployeeAttendanceRecord")]
    public async Task<IActionResult> DeleteRecords([FromQuery] List<long> ids, CancellationToken ct)
    {
        var cfg = await config.GetAsync(ct);
        foreach (var id in ids)
            if (await attendance.GetRecordAsync(id, ct) is { } rec && !await CanModifyAsync((int)rec.EmpNumber, cfg)) return Forbid();
        return Ok(new { deleted = await attendance.DeleteRecordsAsync(ids, ct) });
    }

    /// <summary>Employee Punch In/Out oleh Admin/Supervisor.</summary>
    [HttpPost("proxy/punchin"), RequireScreen("proxyPunchInPunchOut")]
    public async Task<ActionResult<AttendanceRecord>> ProxyPunchIn(ProxyRequest r, CancellationToken ct) =>
        await CanProxyAsync(r.EmpNumber, ct) ? await attendance.PunchInAsync(r.EmpNumber, r.Note, r.At, ct) : Forbid();

    [HttpPost("proxy/punchout"), RequireScreen("proxyPunchInPunchOut")]
    public async Task<ActionResult<AttendanceRecord>> ProxyPunchOut(ProxyRequest r, CancellationToken ct) =>
        await CanProxyAsync(r.EmpNumber, ct) ? await attendance.PunchOutAsync(r.EmpNumber, r.Note, r.At, ct) : Forbid();

    [HttpGet("config"), RequireScreen("configure")]
    public Task<AttendanceConfig> GetConfig(CancellationToken ct) => config.GetAsync(ct);

    [HttpPut("config"), RequireScreen(ScreenAccess.Update, "configure")]
    public async Task<AttendanceConfig> SaveConfig(AttendanceConfig r, CancellationToken ct)
    {
        await config.SaveAsync(r, ct);
        return await config.GetAsync(ct);
    }

    /// <summary>Attendance Total Summary Report (Admin: semua, Supervisor: bawahan).</summary>
    [HttpGet("summary"), RequireScreen("displayAttendanceSummaryReport", "displayAttendanceSummaryReportCriteria")]
    public async Task<ActionResult<List<AttendanceTotalRow>>> Summary([FromQuery] AttendanceSummaryFilter filter, CancellationToken ct)
    {
        if (filter.EmpNumber is int emp && !await access.ManagesAsync(emp)) return Forbid();
        return await attendance.SummaryAsync(filter, await access.VisibleEmployeesAsync(includeSelf: false), ct);
    }

    private async Task<DateTime?> AllowedTimeAsync(DateTime? at, CancellationToken ct) =>
        at is not null && (await config.GetAsync(ct)).UserCanChangeCurrentTime ? at : null;

    private async Task<bool> CanModifyAsync(int empNumber, AttendanceConfig cfg)
    {
        if (access.IsAdmin) return true;
        if (empNumber == access.EmpNumber) return cfg.UserCanModify && await access.CanAsync("editAttendanceRecord");
        return cfg.SupervisorCanModify && await access.CanAsync("editEmployeeAttendanceRecord") && await access.ManagesAsync(empNumber);
    }

    private async Task<bool> CanProxyAsync(int empNumber, CancellationToken ct) =>
        empNumber != access.EmpNumber && await access.ManagesAsync(empNumber) && (access.IsAdmin || (await config.GetAsync(ct)).SupervisorCanModify);
}
