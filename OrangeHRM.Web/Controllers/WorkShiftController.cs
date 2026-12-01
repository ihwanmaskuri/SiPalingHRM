using Microsoft.AspNetCore.Mvc;
using OrangeHRM.Core.Security;
using OrangeHRM.Core.Services;
using OrangeHRM.Entities;
using OrangeHRM.Web.Infrastructure;

namespace OrangeHRM.Web.Controllers;

public class WorkShiftController(IWorkShiftService shifts, UserAccess access) : Controller
{
    [RequireScreen("workShift")]
    public async Task<IActionResult> Index(int? editId, CancellationToken ct)
    {
        var list = await shifts.GetAllAsync(ct);
        ViewBag.Edit = (editId is int id ? list.FirstOrDefault(s => s.Id == id) : null) ?? new WorkShift();
        ViewBag.CanSave = await access.CanAsync("saveWorkShifts");
        ViewBag.CanDelete = await access.CanAsync("workShift", ScreenAccess.Delete);
        return View(list);
    }

    [HttpPost, ValidateAntiForgeryToken, RequireScreen("saveWorkShifts")]
    public async Task<IActionResult> Save(WorkShift input, CancellationToken ct)
    {
        var saved = await shifts.SaveAsync(input, ct);
        TempData[Alerts.Success] = $"Shift '{saved.Name}' disimpan ({saved.HoursPerDay:0.##} jam/hari).";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost, ValidateAntiForgeryToken, RequireScreen(ScreenAccess.Delete, "workShift")]
    public async Task<IActionResult> Delete(int id, CancellationToken ct)
    {
        if (!await shifts.DeleteAsync(id, ct)) return NotFound();
        TempData[Alerts.Success] = "Shift dihapus.";
        return RedirectToAction(nameof(Index));
    }
}
