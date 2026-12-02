using Microsoft.AspNetCore.Mvc;
using OrangeHRM.Core.Security;
using OrangeHRM.Core.Services;
using OrangeHRM.Entities;

namespace OrangeHRM.Api.Controllers;

/// <summary>Leave entitlements, saldo, dan konfigurasi (period, work week, holidays).</summary>
[ApiController]
[Route("api/leave")]
public class LeaveAdminController(ILeaveEntitlementService entitlements, ILeavePeriodService periods,
    ILeaveConfigService config, UserAccess access) : ControllerBase
{
    public record EntitlementRequest(int EmpNumber, long LeaveTypeId, DateTime PeriodDate, decimal Days, string? Note);
    public record PeriodRequest(int Month, int Day);
    public record HolidayRequest(string Name, DateTime Date, bool Recurring, long Length);

    // ---- Entitlements & balance ----
    [HttpGet("entitlements"), RequireScreen("viewLeaveEntitlements", "viewMyLeaveEntitlements")]
    public async Task<ActionResult<List<LeaveEntitlement>>> GetEntitlements(int? empNumber, long? leaveTypeId, DateTime? period, CancellationToken ct)
    {
        if (!await access.CanAsync("viewLeaveEntitlements")) empNumber = access.EmpNumber;
        if (empNumber is int e && e != access.EmpNumber && !await access.ManagesAsync(e)) return Forbid();
        IReadOnlyCollection<int>? scope = empNumber is int one ? new[] { one } : await access.VisibleEmployeesAsync(includeSelf: false);
        return await entitlements.GetEntitlementsAsync(scope, leaveTypeId, await periods.GetPeriodAsync(period ?? DateTime.Today, ct), ct);
    }

    [HttpGet("balances/{empNumber:int}"), RequireScreen("viewLeaveEntitlements", "viewMyLeaveEntitlements")]
    public async Task<ActionResult<List<LeaveBalance>>> GetBalances(int empNumber, DateTime? date, CancellationToken ct)
    {
        if (empNumber != access.EmpNumber && !(await access.CanAsync("viewLeaveEntitlements") && await access.ManagesAsync(empNumber))) return Forbid();
        return await entitlements.GetBalancesAsync(empNumber, date ?? DateTime.Today, ct);
    }

    [HttpPost("entitlements"), RequireScreen("addLeaveEntitlement")]
    public async Task<ActionResult<LeaveEntitlement>> AddEntitlement(EntitlementRequest req, CancellationToken ct)
    {
        if (!await access.ManagesAsync(req.EmpNumber)) return Forbid();
        var p = await periods.GetPeriodAsync(req.PeriodDate, ct);
        return await entitlements.SaveAsync(0, req.EmpNumber, req.LeaveTypeId, p, req.Days, req.Note, access.UserId, ct);
    }

    [HttpPut("entitlements/{id:long}"), RequireScreen("editLeaveEntitlement")]
    public async Task<ActionResult<LeaveEntitlement>> UpdateEntitlement(long id, EntitlementRequest req, CancellationToken ct)
    {
        var existing = await entitlements.GetAsync(id, ct);
        if (existing is null) return NotFound();
        if (!await access.ManagesAsync(existing.EmpNumber)) return Forbid();
        var p = await periods.GetPeriodAsync(existing.FromDate, ct);
        return await entitlements.SaveAsync(id, existing.EmpNumber, existing.LeaveTypeId, p, req.Days, req.Note, access.UserId, ct);
    }

    [HttpDelete("entitlements/{id:long}"), RequireScreen("deleteLeaveEntitlements")]
    public async Task<IActionResult> DeleteEntitlement(long id, CancellationToken ct)
    {
        var existing = await entitlements.GetAsync(id, ct);
        if (existing is null) return NotFound();
        if (!await access.ManagesAsync(existing.EmpNumber)) return Forbid();
        await entitlements.DeleteAsync(id, ct);
        return NoContent();
    }

    // ---- Configure ----
    [HttpGet("periods")]
    public Task<List<LeavePeriod>> GetPeriods(CancellationToken ct) => periods.GetPeriodsAsync(ct);

    [HttpPut("period"), RequireScreen("defineLeavePeriod")]
    public async Task<IActionResult> DefinePeriod(PeriodRequest req, CancellationToken ct)
    {
        await periods.DefineAsync(req.Month, req.Day, ct);
        return NoContent();
    }

    [HttpGet("workweek")]
    public Task<WorkWeek> GetWorkWeek(CancellationToken ct) => config.GetWorkWeekAsync(ct);

    [HttpPut("workweek"), RequireScreen("defineWorkWeek")]
    public async Task<IActionResult> SaveWorkWeek(WorkWeek input, CancellationToken ct)
    {
        await config.SaveWorkWeekAsync(input, ct);
        return NoContent();
    }

    [HttpGet("holidays"), RequireScreen("viewHolidayList")]
    public async Task<List<Holiday>> GetHolidays(DateTime? from, DateTime? to, CancellationToken ct)
    {
        var p = await periods.GetPeriodAsync(DateTime.Today, ct);
        return await config.GetHolidaysAsync(from ?? p.Start, to ?? p.End, ct);
    }

    [HttpPost("holidays"), RequireScreen("saveHolidays", "defineHoliday")]
    public Task<Holiday> AddHoliday(HolidayRequest req, CancellationToken ct) =>
        config.SaveHolidayAsync(0, req.Name, req.Date, req.Recurring, req.Length, ct);

    [HttpPut("holidays/{id:long}"), RequireScreen("saveHolidays", "defineHoliday")]
    public Task<Holiday> UpdateHoliday(long id, HolidayRequest req, CancellationToken ct) =>
        config.SaveHolidayAsync(id, req.Name, req.Date, req.Recurring, req.Length, ct);

    [HttpDelete("holidays/{id:long}"), RequireScreen("deleteHoliday")]
    public async Task<IActionResult> DeleteHoliday(long id, CancellationToken ct) =>
        await config.DeleteHolidayAsync(id, ct) ? NoContent() : NotFound();
}
