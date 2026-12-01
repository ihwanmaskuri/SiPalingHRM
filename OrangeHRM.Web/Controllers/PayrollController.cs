using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using OrangeHRM.Core;
using OrangeHRM.Core.Models;
using OrangeHRM.Core.Services;
using OrangeHRM.Entities;
using OrangeHRM.Web.Infrastructure;
using OrangeHRM.Web.Models;

namespace OrangeHRM.Web.Controllers;

[Authorize(Roles = AppClaims.AdminRole)]
public class PayrollController(IPayrollService payroll, IEmployeeService employees) : Controller
{
    public async Task<IActionResult> Index(string? search, CancellationToken ct)
    {
        ViewBag.Search = search;
        return View(await employees.GetAllAsync(search, ct: ct));
    }

    public async Task<IActionResult> EmployeeSalary(int id, int? editId, CancellationToken ct)
    {
        var vm = await BuildAsync(id, null, ct);
        if (vm is null) return NotFound();

        if (editId.HasValue && vm.Salaries.FirstOrDefault(x => x.Id == editId) is { } s)
        {
            vm.Input = new SalaryInput
            {
                Id = s.Id,
                EmpNumber = id,
                SalaryComponent = s.SalaryComponent ?? string.Empty,
                PayPeriodCode = s.PayPeriodCode,
                CurrencyId = s.CurrencyId,
                Amount = IPayrollService.ParseAmount(s.BasicSalary),
                Comments = s.Comments,
            };
        }
        return View(vm);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> SaveSalary([Bind(Prefix = "Input")] SalaryInput input, CancellationToken ct)
    {
        if (ModelState.IsValid)
        {
            try
            {
                await payroll.SaveSalaryAsync(input, ct);
                TempData[Alerts.Success] = "Data gaji berhasil disimpan.";
                return RedirectToAction(nameof(EmployeeSalary), new { id = input.EmpNumber });
            }
            catch (BusinessRuleException ex)
            {
                ModelState.AddModelError(string.Empty, ex.Message);
            }
        }
        var vm = await BuildAsync(input.EmpNumber, input, ct);
        return vm is null ? NotFound() : View(nameof(EmployeeSalary), vm);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteSalary(int id, int empNumber, CancellationToken ct)
    {
        if (!await payroll.DeleteSalaryAsync(id, ct)) return NotFound();
        TempData[Alerts.Success] = "Data gaji dihapus.";
        return RedirectToAction(nameof(EmployeeSalary), new { id = empNumber });
    }

    private async Task<EmployeeSalaryViewModel?> BuildAsync(int empNumber, SalaryInput? input, CancellationToken ct)
    {
        var emp = await employees.GetByIdAsync(empNumber, ct);
        if (emp is null) return null;

        ViewBag.PayPeriods = new SelectList(await payroll.GetPayPeriodsAsync(ct), nameof(PayPeriod.Code), nameof(PayPeriod.Name));
        ViewBag.Currencies = new SelectList(
            (await payroll.GetCurrenciesAsync(ct)).Select(c => new { c.CurrencyId, Name = $"{c.CurrencyId} - {c.CurrencyName}" }),
            "CurrencyId", "Name");

        return new EmployeeSalaryViewModel
        {
            Employee = emp,
            Salaries = await payroll.GetEmployeeSalariesAsync(empNumber, ct),
            Input = input ?? new SalaryInput { EmpNumber = empNumber, CurrencyId = "IDR", PayPeriodCode = "4" },
        };
    }
}
