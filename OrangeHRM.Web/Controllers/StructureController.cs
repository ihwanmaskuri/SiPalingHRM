using Microsoft.AspNetCore.Mvc;
using OrangeHRM.Core.Security;
using OrangeHRM.Core.Services;
using OrangeHRM.Web.Infrastructure;

namespace OrangeHRM.Web.Controllers;

/// <summary>Struktur organisasi (ohrm_subunit, nested set).</summary>
public class StructureController(IOrganizationService org, UserAccess access) : Controller
{
    [RequireScreen("viewCompanyStructure")]
    public async Task<IActionResult> Index(CancellationToken ct)
    {
        ViewBag.CanEdit = await access.CanAsync("viewCompanyStructure", ScreenAccess.Create | ScreenAccess.Update);
        ViewBag.CanDelete = await access.CanAsync("viewCompanyStructure", ScreenAccess.Delete);
        return View(await org.GetSubunitTreeAsync(ct));
    }

    [HttpPost, ValidateAntiForgeryToken, RequireScreen(ScreenAccess.Create, "viewCompanyStructure")]
    public async Task<IActionResult> Add(int parentId, string name, string? unitId, string? description, CancellationToken ct)
    {
        var unit = await org.AddSubunitAsync(parentId, name, unitId, description, ct);
        TempData[Alerts.Success] = $"Unit '{unit.Name}' ditambahkan.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost, ValidateAntiForgeryToken, RequireScreen(ScreenAccess.Update, "viewCompanyStructure")]
    public async Task<IActionResult> Update(int id, string name, string? unitId, string? description, CancellationToken ct)
    {
        await org.UpdateSubunitAsync(id, name, unitId, description, ct);
        TempData[Alerts.Success] = "Unit diperbarui.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost, ValidateAntiForgeryToken, RequireScreen(ScreenAccess.Delete, "viewCompanyStructure")]
    public async Task<IActionResult> Delete(int id, CancellationToken ct)
    {
        await org.DeleteSubunitAsync(id, ct);
        TempData[Alerts.Success] = "Unit dan sub-unitnya dihapus.";
        return RedirectToAction(nameof(Index));
    }

    /// <summary>Hitung ulang lft/rgt/level bila data nested set rusak (mis. hasil input manual ke DB).</summary>
    [HttpPost, ValidateAntiForgeryToken, RequireScreen(ScreenAccess.Update, "viewCompanyStructure")]
    public async Task<IActionResult> Repair(CancellationToken ct)
    {
        var changed = await org.RepairSubunitTreeAsync(ct);
        TempData[Alerts.Success] = changed == 0 ? "Struktur sudah konsisten." : $"Struktur diperbaiki ({changed} unit diperbarui).";
        return RedirectToAction(nameof(Index));
    }
}
