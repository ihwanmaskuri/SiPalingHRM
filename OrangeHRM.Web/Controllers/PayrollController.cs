using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using OrangeHRM.Core;
using OrangeHRM.Core.Models;
using OrangeHRM.Core.Security;
using OrangeHRM.Core.Services;
using OrangeHRM.Entities;
using OrangeHRM.Web.Infrastructure;
using OrangeHRM.Web.Models;

namespace OrangeHRM.Web.Controllers;

/// <summary>Salary employee (PIM - Salary). Hak akses dari data group salary_details.</summary>
public class PayrollController(IPayrollService payroll, IEmployeeService employees, UserAccess access) : Controller
{
    [RequireScreen("viewEmployeeList")]
    public async Task<IActionResult> Index(string? search, CancellationToken ct)
    {
        ViewBag.Search = search;
        var scope = await access.VisibleEmployeesAsync(includeSelf: false);
        return View(await employees.GetAllAsync(search, ct: ct, onlyEmpNumbers: scope));
    }

    [RequireScreen("viewSalaryList")]
    public async Task<IActionResult> EmployeeSalary(int id, int? editId, CancellationToken ct)
    {
        var perm = await PermissionForAsync(id);
        if (!perm.Read) return Forbid();

        var vm = await BuildAsync(id, null, perm, ct);
        if (vm is null) return NotFound();

        if (editId.HasValue && perm.Update && vm.Salaries.FirstOrDefault(x => x.Id == editId) is { } s)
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

    [HttpPost, ValidateAntiForgeryToken, RequireScreen("viewSalaryList")]
    public async Task<IActionResult> SaveSalary([Bind(Prefix = "Input")] SalaryInput input, CancellationToken ct)
    {
        var perm = await PermissionForAsync(input.EmpNumber);
        if (input.Id == 0 ? !perm.Create : !perm.Update) return Forbid();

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
        var vm = await BuildAsync(input.EmpNumber, input, perm, ct);
        return vm is null ? NotFound() : View(nameof(EmployeeSalary), vm);
    }

    [HttpPost, ValidateAntiForgeryToken, RequireScreen("viewSalaryList")]
    public async Task<IActionResult> DeleteSalary(int id, int empNumber, CancellationToken ct)
    {
        var salary = await payroll.GetSalaryByIdAsync(id, ct);
        if (salary is null) return NotFound();
        if (!(await PermissionForAsync(salary.EmpNumber)).Delete) return Forbid();

        await payroll.DeleteSalaryAsync(id, ct);
        TempData[Alerts.Success] = "Data gaji dihapus.";
        return RedirectToAction(nameof(EmployeeSalary), new { id = salary.EmpNumber });
    }

    /// <summary>Hak salary_details; data employee lain hanya bila dikelola (Admin / atasan).</summary>
    private async Task<CrudPermission> PermissionForAsync(int empNumber)
    {
        if (empNumber != access.EmpNumber && !await access.ManagesAsync(empNumber)) return CrudPermission.None;
        return await access.DataGroupAsync("salary_details", empNumber);
    }

    private async Task<EmployeeSalaryViewModel?> BuildAsync(int empNumber, SalaryInput? input, CrudPermission perm, CancellationToken ct)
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
            Permission = perm,
        };
    }
}
