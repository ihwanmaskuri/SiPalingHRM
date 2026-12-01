using Microsoft.AspNetCore.Mvc;
using OrangeHRM.Core.Security;
using OrangeHRM.Core.Services;
using OrangeHRM.Web.Infrastructure;

namespace OrangeHRM.Web.Controllers;

/// <summary>Halaman generik master data Admin: /Lookup/{kind} (lihat <see cref="LookupRegistry"/>).</summary>
[RequireScreen("viewAdminModule")]
[Route("Lookup/{kind}")]
public class LookupController(UserAccess access, IServiceProvider services) : Controller
{
    [HttpGet("")]
    public async Task<IActionResult> Index(string kind, int? editId, CancellationToken ct)
    {
        var k = LookupRegistry.Find(kind);
        if (k is null) return NotFound();
        if (!await access.CanAsync(k.ViewUrl)) return Forbid();

        ViewBag.Kind = k;
        ViewBag.EditId = editId;
        ViewBag.CanSave = await CanSaveAsync(k);
        ViewBag.CanDelete = await CanDeleteAsync(k);
        return View(await LookupRegistry.CreateAdapter(services, k).GetAllAsync(ct));
    }

    [HttpPost("save"), ValidateAntiForgeryToken]
    public async Task<IActionResult> Save(string kind, int id, string name, string? description, CancellationToken ct)
    {
        var k = LookupRegistry.Find(kind);
        if (k is null) return NotFound();
        if (!await CanSaveAsync(k)) return Forbid();

        await LookupRegistry.CreateAdapter(services, k).SaveAsync(id, name, description, ct); // error -> BusinessRuleExceptionFilter
        TempData[Alerts.Success] = $"'{name.Trim()}' berhasil disimpan.";
        return RedirectToAction(nameof(Index), new { kind = k.Key });
    }

    [HttpPost("delete/{id:int}"), ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(string kind, int id, CancellationToken ct)
    {
        var k = LookupRegistry.Find(kind);
        if (k is null) return NotFound();
        if (!await CanDeleteAsync(k)) return Forbid();

        if (!await LookupRegistry.CreateAdapter(services, k).DeleteAsync(id, ct)) return NotFound();
        TempData[Alerts.Success] = "Data berhasil dihapus.";
        return RedirectToAction(nameof(Index), new { kind = k.Key });
    }

    private async Task<bool> CanSaveAsync(LookupKind k) =>
        await access.CanAsync(k.SaveUrl) || await access.CanAsync(k.ViewUrl, ScreenAccess.Create | ScreenAccess.Update);

    private async Task<bool> CanDeleteAsync(LookupKind k) =>
        k.DeleteUrl is not null ? await access.CanAsync(k.DeleteUrl) : await access.CanAsync(k.ViewUrl, ScreenAccess.Delete);
}
