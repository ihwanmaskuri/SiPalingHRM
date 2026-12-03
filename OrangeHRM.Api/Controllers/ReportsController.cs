using Microsoft.AspNetCore.Mvc;
using OrangeHRM.Core.Security;
using OrangeHRM.Core.Services;
using OrangeHRM.Entities;

namespace OrangeHRM.Api.Controllers;

/// <summary>Laporan PIM (ohrm_report PIM_DEFINED) dan Leave Entitlements &amp; Usage.</summary>
[ApiController]
[Route("api/reports")]
public class ReportsController(IPimReportService pim, ILeaveReportService leaveReports, ILeavePeriodService periods,
    AppFormat fmt, UserAccess access) : ControllerBase
{
    public record PimReportRequest(string Name, List<long> FieldIds, List<int>? GroupIdsWithHeader, PimReportCriteria? Criteria);

    [HttpGet("pim"), RequireScreen("viewDefinedPredefinedReports")]
    public Task<List<Report>> List(CancellationToken ct) => pim.GetReportsAsync(ct);

    /// <summary>Daftar kolom yang bisa dipilih (id = ohrm_display_field.display_field_id).</summary>
    [HttpGet("pim/fields"), RequireScreen("definePredefinedReport")]
    public IActionResult Fields() => Ok(PimReportCatalog.Groups.Select(g => new
    {
        g.Id, g.Name, fields = PimReportCatalog.Fields.Where(f => f.GroupId == g.Id).Select(f => new { f.Id, f.Label }),
    }));

    [HttpGet("pim/{id:long}"), RequireScreen("definePredefinedReport")]
    public async Task<ActionResult<PimReportDefinition>> Get(long id, CancellationToken ct)
    {
        var def = await pim.GetDefinitionAsync(id, ct);
        return def is null ? NotFound() : def;
    }

    [HttpPost("pim"), RequireScreen("definePredefinedReport")]
    public async Task<IActionResult> Create(PimReportRequest req, CancellationToken ct)
    {
        var r = await pim.SaveDefinitionAsync(new PimReportDefinition(0, req.Name, req.FieldIds, req.GroupIdsWithHeader ?? new(), req.Criteria ?? new()), ct);
        return Created($"/api/reports/pim/{r.Id}", new { r.Id, r.Name });
    }

    [HttpPut("pim/{id:long}"), RequireScreen("definePredefinedReport")]
    public async Task<IActionResult> Update(long id, PimReportRequest req, CancellationToken ct)
    {
        await pim.SaveDefinitionAsync(new PimReportDefinition(id, req.Name, req.FieldIds, req.GroupIdsWithHeader ?? new(), req.Criteria ?? new()), ct);
        return NoContent();
    }

    [HttpDelete("pim/{id:long}"), RequireScreen(ScreenAccess.Delete, "viewDefinedPredefinedReports")]
    public async Task<IActionResult> Delete(long id, CancellationToken ct) => await pim.DeleteAsync(id, ct) ? NoContent() : NotFound();

    /// <summary>Jalankan laporan; format=csv untuk unduhan CSV.</summary>
    [HttpGet("pim/{id:long}/run"), RequireScreen("displayPredefinedReport")]
    public async Task<IActionResult> Run(long id, string? format, CancellationToken ct)
    {
        var def = await pim.GetDefinitionAsync(id, ct);
        if (def is null) return NotFound();
        var result = await pim.RunAsync(def, fmt.DateFormat, ct);
        return format == "csv"
            ? File(CsvExport.Build(result.FlatHeader, result.Rows), "text/csv", $"report_{id}.csv")
            : Ok(result);
    }

    /// <summary>Leave Entitlements &amp; Usage: by=type (leaveTypeId wajib) atau by=employee (empNumber).</summary>
    [HttpGet("leave"), RequireScreen("viewLeaveBalanceReport", "viewMyLeaveBalanceReport")]
    public async Task<ActionResult<List<LeaveReportRow>>> Leave(string by, long? leaveTypeId, int? empNumber, DateTime? period,
        [FromQuery] LeaveReportFilter filter, CancellationToken ct)
    {
        var p = await periods.GetPeriodAsync(period ?? DateTime.Today, ct);
        var canOthers = await access.CanAsync("viewLeaveBalanceReport");
        if (by == "type" && canOthers && leaveTypeId is long lt)
            return await leaveReports.ByLeaveTypeAsync(lt, p, filter, await access.VisibleEmployeesAsync(includeSelf: false), ct);

        var emp = canOthers ? empNumber ?? access.EmpNumber : access.EmpNumber;
        if (emp is null) return BadRequest(new ProblemDetails { Title = "empNumber atau leaveTypeId wajib diisi." });
        if (emp != access.EmpNumber && !await access.ManagesAsync(emp.Value)) return Forbid();
        return await leaveReports.ByEmployeeAsync(emp.Value, p, ct);
    }
}
