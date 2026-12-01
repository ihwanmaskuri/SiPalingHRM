using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using OrangeHRM.Core.Models;
using OrangeHRM.Core.Services;
using OrangeHRM.Entities;

namespace OrangeHRM.Api.Controllers;

[ApiController]
[Route("api/payroll")]
[Authorize(Roles = "Admin")]
public class PayrollController(IPayrollService payroll) : ControllerBase
{
    [HttpGet("employee/{empNumber:int}")]
    public Task<List<EmpBasicSalary>> GetEmployeeSalaries(int empNumber, CancellationToken ct) =>
        payroll.GetEmployeeSalariesAsync(empNumber, ct);

    /// <summary>Id = 0 untuk tambah, Id &gt; 0 untuk update.</summary>
    [HttpPost("salary")]
    public Task<EmpBasicSalary> SaveSalary(SalaryInput input, CancellationToken ct) => payroll.SaveSalaryAsync(input, ct);

    [HttpDelete("salary/{id:int}")]
    public async Task<IActionResult> DeleteSalary(int id, CancellationToken ct) =>
        await payroll.DeleteSalaryAsync(id, ct) ? NoContent() : NotFound();

    [HttpGet("payperiods")]
    public Task<List<PayPeriod>> GetPayPeriods(CancellationToken ct) => payroll.GetPayPeriodsAsync(ct);

    [HttpGet("currencies")]
    public Task<List<CurrencyType>> GetCurrencies(CancellationToken ct) => payroll.GetCurrenciesAsync(ct);
}
