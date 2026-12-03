using Microsoft.AspNetCore.Mvc;
using OrangeHRM.Core.Models;
using OrangeHRM.Core.Security;
using OrangeHRM.Core.Services;
using OrangeHRM.Entities;

namespace OrangeHRM.Api.Controllers;

/// <summary>Salary employee; hak akses dari data group salary_details.</summary>
[ApiController]
[Route("api/payroll")]
public class PayrollController(IPayrollService payroll, UserAccess access) : ControllerBase
{
    [HttpGet("employee/{empNumber:int}"), RequireScreen("viewSalaryList")]
    public async Task<ActionResult<List<EmpBasicSalary>>> GetEmployeeSalaries(int empNumber, CancellationToken ct)
    {
        if (!(await PermissionForAsync(empNumber)).Read) return Forbid();
        return await payroll.GetEmployeeSalariesAsync(empNumber, ct);
    }

    /// <summary>Id = 0 untuk tambah, Id &gt; 0 untuk update.</summary>
    [HttpPost("salary"), RequireScreen("viewSalaryList")]
    public async Task<ActionResult<EmpBasicSalary>> SaveSalary(SalaryInput input, CancellationToken ct)
    {
        var perm = await PermissionForAsync(input.EmpNumber);
        if (input.Id == 0 ? !perm.Create : !perm.Update) return Forbid();
        return await payroll.SaveSalaryAsync(input, ct);
    }

    [HttpDelete("salary/{id:int}"), RequireScreen("viewSalaryList")]
    public async Task<IActionResult> DeleteSalary(int id, CancellationToken ct)
    {
        var salary = await payroll.GetSalaryByIdAsync(id, ct);
        if (salary is null) return NotFound();
        if (!(await PermissionForAsync(salary.EmpNumber)).Delete) return Forbid();
        await payroll.DeleteSalaryAsync(id, ct);
        return NoContent();
    }

    [HttpGet("payperiods")]
    public Task<List<PayPeriod>> GetPayPeriods(CancellationToken ct) => payroll.GetPayPeriodsAsync(ct);

    [HttpGet("currencies")]
    public Task<List<CurrencyType>> GetCurrencies(CancellationToken ct) => payroll.GetCurrenciesAsync(ct);

    private async Task<CrudPermission> PermissionForAsync(int empNumber)
    {
        if (empNumber != access.EmpNumber && !await access.ManagesAsync(empNumber)) return CrudPermission.None;
        return await access.DataGroupAsync("salary_details", empNumber);
    }
}
