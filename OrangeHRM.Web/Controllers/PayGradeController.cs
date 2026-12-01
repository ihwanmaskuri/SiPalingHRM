using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using OrangeHRM.Core.Security;
using OrangeHRM.Core.Services;
using OrangeHRM.Entities;
using OrangeHRM.Web.Infrastructure;

namespace OrangeHRM.Web.Controllers;

/// <summary>Detail pay grade: rentang gaji per mata uang (ohrm_pay_grade_currency).</summary>
public class PayGradeController(IPayGradeService payGrades, IPayrollService payroll) : Controller
{
    [RequireScreen("viewPayGrades")]
    public async Task<IActionResult> Edit(int id, CancellationToken ct)
    {
        var grade = await payGrades.GetWithCurrenciesAsync(id, ct);
        if (grade is null) return NotFound();
        ViewBag.Currencies = new SelectList(
            (await payroll.GetCurrenciesAsync(ct)).Select(c => new { c.CurrencyId, Name = $"{c.CurrencyId} - {c.CurrencyName}" }),
            "CurrencyId", "Name");
        return View(grade);
    }

    [HttpPost, ValidateAntiForgeryToken, RequireScreen("savePayGradeCurrency")]
    public async Task<IActionResult> SaveCurrency(int payGradeId, string currencyId, double? minSalary, double? maxSalary, CancellationToken ct)
    {
        await payGrades.SaveCurrencyAsync(payGradeId, currencyId, minSalary, maxSalary, ct);
        TempData[Alerts.Success] = $"Currency {currencyId} disimpan.";
        return RedirectToAction(nameof(Edit), new { id = payGradeId });
    }

    [HttpPost, ValidateAntiForgeryToken, RequireScreen("deletePayGradeCurrency")]
    public async Task<IActionResult> DeleteCurrency(int payGradeId, string currencyId, CancellationToken ct)
    {
        if (!await payGrades.DeleteCurrencyAsync(payGradeId, currencyId, ct)) return NotFound();
        TempData[Alerts.Success] = $"Currency {currencyId} dihapus.";
        return RedirectToAction(nameof(Edit), new { id = payGradeId });
    }
}
