using Microsoft.AspNetCore.Mvc;
using OrangeHRM.Core.Security;
using OrangeHRM.Core.Services;
using OrangeHRM.Entities;

namespace OrangeHRM.Api.Controllers;

/// <summary>
/// Master data Admin. kind: pay-grade, employment-status, job-category, skill, education,
/// license, language, membership, nationality.
/// </summary>
[ApiController]
[Route("api/admin")]
public class MasterDataController(UserAccess access, IServiceProvider services, IWorkShiftService shifts,
    IOrganizationService org, IPayGradeService payGrades) : ControllerBase
{
    public record LookupRequest(string Name, string? Description);
    public record SubunitRequest(string Name, string? UnitId, string? Description);
    public record PayGradeCurrencyRequest(string CurrencyId, double? MinSalary, double? MaxSalary);

    // ---------- lookup generik ----------
    [HttpGet("lookups/{kind}")]
    public async Task<ActionResult<List<object>>> GetLookup(string kind, CancellationToken ct)
    {
        var k = LookupRegistry.Find(kind);
        if (k is null) return NotFound();
        if (!await access.CanAsync(k.ViewUrl)) return Forbid();
        // object: serialisasi memakai tipe runtime (mis. Skill ikut Description)
        return (await LookupRegistry.CreateAdapter(services, k).GetAllAsync(ct)).Cast<object>().ToList();
    }

    [HttpPost("lookups/{kind}")]
    public Task<IActionResult> CreateLookup(string kind, LookupRequest req, CancellationToken ct) => SaveLookup(kind, 0, req, ct);

    [HttpPut("lookups/{kind}/{id:int}")]
    public Task<IActionResult> UpdateLookup(string kind, int id, LookupRequest req, CancellationToken ct) => SaveLookup(kind, id, req, ct);

    [HttpDelete("lookups/{kind}/{id:int}")]
    public async Task<IActionResult> DeleteLookup(string kind, int id, CancellationToken ct)
    {
        var k = LookupRegistry.Find(kind);
        if (k is null) return NotFound();
        var allowed = k.DeleteUrl is not null ? await access.CanAsync(k.DeleteUrl) : await access.CanAsync(k.ViewUrl, ScreenAccess.Delete);
        if (!allowed) return Forbid();
        return await LookupRegistry.CreateAdapter(services, k).DeleteAsync(id, ct) ? NoContent() : NotFound();
    }

    private async Task<IActionResult> SaveLookup(string kind, int id, LookupRequest req, CancellationToken ct)
    {
        var k = LookupRegistry.Find(kind);
        if (k is null) return NotFound();
        if (!await access.CanAsync(k.SaveUrl) && !await access.CanAsync(k.ViewUrl, ScreenAccess.Create | ScreenAccess.Update)) return Forbid();
        await LookupRegistry.CreateAdapter(services, k).SaveAsync(id, req.Name, req.Description, ct);
        return NoContent();
    }

    // ---------- pay grade currency ----------
    [HttpGet("paygrades/{id:int}"), RequireScreen("viewPayGrades")]
    public async Task<ActionResult<PayGrade>> GetPayGrade(int id, CancellationToken ct) =>
        await payGrades.GetWithCurrenciesAsync(id, ct) is { } g ? g : NotFound();

    [HttpPut("paygrades/{id:int}/currencies"), RequireScreen("savePayGradeCurrency")]
    public async Task<IActionResult> SavePayGradeCurrency(int id, PayGradeCurrencyRequest req, CancellationToken ct)
    {
        await payGrades.SaveCurrencyAsync(id, req.CurrencyId, req.MinSalary, req.MaxSalary, ct);
        return NoContent();
    }

    [HttpDelete("paygrades/{id:int}/currencies/{currencyId}"), RequireScreen("deletePayGradeCurrency")]
    public async Task<IActionResult> DeletePayGradeCurrency(int id, string currencyId, CancellationToken ct) =>
        await payGrades.DeleteCurrencyAsync(id, currencyId, ct) ? NoContent() : NotFound();

    // ---------- work shift ----------
    [HttpGet("workshifts"), RequireScreen("workShift")]
    public Task<List<WorkShift>> GetWorkShifts(CancellationToken ct) => shifts.GetAllAsync(ct);

    [HttpPost("workshifts"), RequireScreen("saveWorkShifts")]
    public Task<WorkShift> SaveWorkShift(WorkShift input, CancellationToken ct) => shifts.SaveAsync(input, ct);

    [HttpDelete("workshifts/{id:int}"), RequireScreen(ScreenAccess.Delete, "workShift")]
    public async Task<IActionResult> DeleteWorkShift(int id, CancellationToken ct) =>
        await shifts.DeleteAsync(id, ct) ? NoContent() : NotFound();

    // ---------- location ----------
    [HttpGet("locations/search"), RequireScreen("viewLocations")]
    public Task<List<LocationListItem>> SearchLocations(string? name, string? city, string? countryCode, CancellationToken ct) =>
        org.GetLocationsAsync(name, city, countryCode, ct);

    [HttpPost("locations"), RequireScreen("saveLocation")]
    public Task<Location> SaveLocation(Location input, CancellationToken ct) => org.SaveLocationAsync(input, ct);

    [HttpDelete("locations/{id:int}"), RequireScreen(ScreenAccess.Delete, "viewLocations")]
    public async Task<IActionResult> DeleteLocation(int id, CancellationToken ct) =>
        await org.DeleteLocationAsync(id, ct) ? NoContent() : NotFound();

    [HttpGet("countries")]
    public Task<List<Country>> GetCountries(CancellationToken ct) => org.GetCountriesAsync(ct);

    // ---------- struktur organisasi ----------
    [HttpGet("structure"), RequireScreen("viewCompanyStructure")]
    public Task<List<SubunitNode>> GetStructure(CancellationToken ct) => org.GetSubunitTreeAsync(ct);

    [HttpPost("structure/{parentId:int}/children"), RequireScreen(ScreenAccess.Create, "viewCompanyStructure")]
    public async Task<IActionResult> AddSubunit(int parentId, SubunitRequest req, CancellationToken ct)
    {
        var unit = await org.AddSubunitAsync(parentId, req.Name, req.UnitId, req.Description, ct);
        return Created($"/api/admin/structure/{unit.Id}", new { unit.Id, unit.Name });
    }

    [HttpPut("structure/{id:int}"), RequireScreen(ScreenAccess.Update, "viewCompanyStructure")]
    public async Task<IActionResult> UpdateSubunit(int id, SubunitRequest req, CancellationToken ct)
    {
        await org.UpdateSubunitAsync(id, req.Name, req.UnitId, req.Description, ct);
        return NoContent();
    }

    [HttpDelete("structure/{id:int}"), RequireScreen(ScreenAccess.Delete, "viewCompanyStructure")]
    public async Task<IActionResult> DeleteSubunit(int id, CancellationToken ct)
    {
        await org.DeleteSubunitAsync(id, ct);
        return NoContent();
    }
}
