using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using OrangeHRM.Core;
using OrangeHRM.Core.Models;
using OrangeHRM.Core.Services;
using OrangeHRM.Web.Infrastructure;

namespace OrangeHRM.Web.Controllers;

public class PerformanceController(IPerformanceService performance, IEmployeeService employees) : Controller
{
    public async Task<IActionResult> Index(CancellationToken ct)
    {
        var isAdmin = User.IsAdmin();
        var empNumber = User.GetEmpNumber();
        if (!isAdmin && empNumber is null) return View("NoEmployee");
        ViewBag.IsAdmin = isAdmin;
        return View(await performance.GetReviewsAsync(isAdmin ? null : empNumber, ct));
    }

    public async Task<IActionResult> Kpis(int jobTitleId, CancellationToken ct) =>
        Json(await performance.GetKpisByJobTitleAsync(jobTitleId, ct));

    [Authorize(Roles = AppClaims.AdminRole)]
    public async Task<IActionResult> Create(CancellationToken ct)
    {
        await LoadEmployeesAsync(null, ct);
        var today = DateTime.Today;
        return View(new PerformanceReviewInput
        {
            WorkPeriodStart = new DateTime(today.Year, 1, 1),
            WorkPeriodEnd = new DateTime(today.Year, 12, 31),
            DueDate = today.AddDays(14),
        });
    }

    [HttpPost, ValidateAntiForgeryToken, Authorize(Roles = AppClaims.AdminRole)]
    public async Task<IActionResult> Create(PerformanceReviewInput input, CancellationToken ct)
    {
        if (ModelState.IsValid)
        {
            try
            {
                await performance.CreateReviewAsync(input, ct);
                TempData[Alerts.Success] = "Performance review berhasil dibuat.";
                return RedirectToAction(nameof(Index));
            }
            catch (BusinessRuleException ex)
            {
                ModelState.AddModelError(string.Empty, ex.Message);
            }
        }
        await LoadEmployeesAsync(input.EmpNumber, ct);
        return View(input);
    }

    private async Task LoadEmployeesAsync(int? selected, CancellationToken ct) =>
        ViewBag.Employees = new SelectList(
            (await employees.GetAllAsync(ct: ct)).Select(e => new { e.EmpNumber, Name = e.FullName }),
            "EmpNumber", "Name", selected);
}
