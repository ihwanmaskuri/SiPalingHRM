using System.Text;
using Microsoft.AspNetCore.Mvc;
using OrangeHRM.Core.Security;
using OrangeHRM.Core.Services;
using OrangeHRM.Entities;
using OrangeHRM.Web.Infrastructure;

namespace OrangeHRM.Web.Controllers;

/// <summary>PIM → Configuration: Custom Fields dan Data Import (CSV).</summary>
public class PimConfigController(ICustomFieldService customFields, IEmployeeImportService importer, UserAccess access) : Controller
{
    [RequireScreen("listCustomFields")]
    public async Task<IActionResult> CustomFields(int? edit, CancellationToken ct)
    {
        var list = await customFields.GetAllAsync(ct);
        ViewBag.Edit = list.FirstOrDefault(f => f.FieldNum == edit) ?? new CustomField { Screen = "personal" };
        ViewBag.CanSave = await access.CanAsync("saveCustomFields");
        ViewBag.CanDelete = await access.CanAsync("listCustomFields", ScreenAccess.Delete);
        return View(list);
    }

    [HttpPost, ValidateAntiForgeryToken, RequireScreen("saveCustomFields")]
    public async Task<IActionResult> SaveCustomField(CustomField input, CancellationToken ct)
    {
        var saved = await customFields.SaveAsync(input, ct); // error -> BusinessRuleExceptionFilter
        TempData[Alerts.Success] = $"Custom field '{saved.Name}' disimpan.";
        return RedirectToAction(nameof(CustomFields));
    }

    [HttpPost, ValidateAntiForgeryToken, RequireScreen(ScreenAccess.Delete, "listCustomFields")]
    public async Task<IActionResult> DeleteCustomField(int fieldNum, CancellationToken ct)
    {
        if (!await customFields.DeleteAsync(fieldNum, ct)) return NotFound();
        TempData[Alerts.Success] = "Custom field dihapus beserta nilainya di semua employee.";
        return RedirectToAction(nameof(CustomFields));
    }

    [RequireScreen("pimCsvImport")]
    public IActionResult Import() => View();

    [RequireScreen("pimCsvImport")]
    public IActionResult ImportTemplate() =>
        File(Encoding.UTF8.GetPreamble().Concat(Encoding.UTF8.GetBytes(importer.Template)).ToArray(), "text/csv", "importData.csv");

    [HttpPost, ValidateAntiForgeryToken, RequireScreen("pimCsvImport"), RequestSizeLimit(5 * 1024 * 1024)]
    public async Task<IActionResult> Import(IFormFile? file, CancellationToken ct)
    {
        if (file is null || file.Length == 0)
        {
            TempData[Alerts.Error] = "Pilih file CSV.";
            return RedirectToAction(nameof(Import));
        }
        await using var stream = file.OpenReadStream();
        var result = await importer.ImportAsync(stream, ct);
        return View("ImportResult", result);
    }
}
