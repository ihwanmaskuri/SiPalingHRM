using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using OrangeHRM.Core;
using OrangeHRM.Core.Models;
using OrangeHRM.Core.Security;
using OrangeHRM.Core.Services;
using OrangeHRM.Web.Infrastructure;

namespace OrangeHRM.Web.Controllers;

public class PerformanceController(IPerformanceService performance, IEmployeeService employees, UserAccess access) : Controller
{
    /// <summary>Admin: semua review; Supervisor: review bawahan + milik sendiri; ESS: milik sendiri.</summary>
    [RequireScreen("myPerformanceReview", "searchPerformanceReview", "searchEvaluatePerformanceReview")]
    public async Task<IActionResult> Index(CancellationToken ct)
    {
        IReadOnlyCollection<int>? scope;
        if (access.IsAdmin && await access.CanAsync("searchPerformanceReview")) scope = null;
        else if (await access.CanAsync("searchEvaluatePerformanceReview")) scope = await access.VisibleEmployeesAsync(includeSelf: true);
        else if (access.EmpNumber is int me) scope = new[] { me };
        else return View("NoEmployee");

        ViewBag.ShowAll = scope is null || scope.Count > 1;
        ViewBag.CanAdd = await access.CanAsync("saveReview");
        return View(await performance.GetReviewsAsync(scope, ct));
    }

    [RequireScreen("searchKpi", "saveReview")]
    public async Task<IActionResult> Kpis(int jobTitleId, CancellationToken ct) =>
        Json(await performance.GetKpisByJobTitleAsync(jobTitleId, ct));

    [RequireScreen("saveReview")]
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

    [HttpPost, ValidateAntiForgeryToken, RequireScreen("saveReview")]
    public async Task<IActionResult> Create(PerformanceReviewInput input, CancellationToken ct)
    {
        if (input.EmpNumber is int target && !await access.ManagesAsync(target)) return Forbid();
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

    private async Task LoadEmployeesAsync(int? selected, CancellationToken ct)
    {
        var scope = await access.VisibleEmployeesAsync(includeSelf: false);
        ViewBag.Employees = new SelectList(
            (await employees.GetAllAsync(ct: ct, onlyEmpNumbers: scope)).Select(e => new { e.EmpNumber, Name = e.FullName }),
            "EmpNumber", "Name", selected);
    }
}
