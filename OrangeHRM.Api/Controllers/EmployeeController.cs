using Microsoft.AspNetCore.Mvc;
using OrangeHRM.Core.Security;
using OrangeHRM.Core.Services;
using OrangeHRM.Entities;

namespace OrangeHRM.Api.Controllers;

[ApiController]
[Route("api/employees")]
public class EmployeeController(IEmployeeService employees, UserAccess access) : ControllerBase
{
    /// <summary>Daftar employee. Admin: semua; Supervisor: bawahannya.</summary>
    [HttpGet, RequireScreen("viewEmployeeList")]
    public async Task<List<Employee>> Get(string? search, bool includePast = false, CancellationToken ct = default) =>
        await employees.GetAllAsync(search, includePast, ct, await access.VisibleEmployeesAsync(includeSelf: false));

    /// <summary>Detail employee: diri sendiri, bawahan, atau semua (Admin).</summary>
    [HttpGet("{id:int}"), RequireScreen("viewEmployeeList", "viewMyDetails")]
    public async Task<ActionResult<Employee>> Get(int id, CancellationToken ct)
    {
        if (id != access.EmpNumber && !await access.ManagesAsync(id)) return Forbid();
        var emp = await employees.GetByIdAsync(id, ct);
        return emp is null ? NotFound() : emp;
    }

    [HttpGet("me"), RequireScreen("viewMyDetails")]
    public async Task<ActionResult<Employee>> Me(CancellationToken ct)
    {
        if (access.EmpNumber is not int empNumber) return NotFound();
        var emp = await employees.GetByIdAsync(empNumber, ct);
        return emp is null ? NotFound() : emp;
    }

    [HttpPost, RequireScreen("addEmployee")]
    public async Task<ActionResult<Employee>> Post(Employee employee, CancellationToken ct)
    {
        var created = await employees.CreateAsync(employee, ct);
        return CreatedAtAction(nameof(Get), new { id = created.EmpNumber }, created);
    }

    [HttpPut("{id:int}"), RequireScreen("viewPersonalDetails")]
    public async Task<IActionResult> Put(int id, Employee employee, CancellationToken ct)
    {
        if (id != employee.EmpNumber) return BadRequest();
        if (id != access.EmpNumber && !await access.ManagesAsync(id)) return Forbid();
        if (!(await access.DataGroupAsync("personal_information", id)).Update) return Forbid();

        var canChangeId = (await access.DataGroupAsync("job_details", id)).Update;
        return await employees.UpdateAsync(employee, ct, canChangeId) ? NoContent() : NotFound();
    }

    [HttpDelete("{id:int}"), RequireScreen("deleteEmployees")]
    public async Task<IActionResult> Delete(int id, CancellationToken ct)
    {
        if (id == access.EmpNumber)
            return BadRequest(new ProblemDetails { Title = "Tidak bisa menghapus data employee Anda sendiri." });
        return await employees.DeleteAsync(id, ct) ? NoContent() : NotFound();
    }
}
