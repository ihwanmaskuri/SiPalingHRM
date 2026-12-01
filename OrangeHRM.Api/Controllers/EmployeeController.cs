using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using OrangeHRM.Api.Infrastructure;
using OrangeHRM.Core.Services;
using OrangeHRM.Entities;

namespace OrangeHRM.Api.Controllers;

[ApiController]
[Route("api/employees")]
public class EmployeeController(IEmployeeService employees) : ControllerBase
{
    [HttpGet, Authorize(Roles = "Admin")]
    public Task<List<Employee>> Get(string? search, bool includePast = false, CancellationToken ct = default) =>
        employees.GetAllAsync(search, includePast, ct);

    /// <summary>Admin bisa melihat siapa saja; user lain hanya dirinya sendiri.</summary>
    [HttpGet("{id:int}")]
    public async Task<ActionResult<Employee>> Get(int id, CancellationToken ct)
    {
        if (!User.IsAdmin() && User.GetEmpNumber() != id) return Forbid();
        var emp = await employees.GetByIdAsync(id, ct);
        return emp is null ? NotFound() : emp;
    }

    [HttpGet("me")]
    public async Task<ActionResult<Employee>> Me(CancellationToken ct)
    {
        var empNumber = User.GetEmpNumber();
        if (empNumber is null) return NotFound();
        var emp = await employees.GetByIdAsync(empNumber.Value, ct);
        return emp is null ? NotFound() : emp;
    }

    [HttpPost, Authorize(Roles = "Admin")]
    public async Task<ActionResult<Employee>> Post(Employee employee, CancellationToken ct)
    {
        var created = await employees.CreateAsync(employee, ct);
        return CreatedAtAction(nameof(Get), new { id = created.EmpNumber }, created);
    }

    [HttpPut("{id:int}"), Authorize(Roles = "Admin")]
    public async Task<IActionResult> Put(int id, Employee employee, CancellationToken ct)
    {
        if (id != employee.EmpNumber) return BadRequest();
        return await employees.UpdateAsync(employee, ct) ? NoContent() : NotFound();
    }

    [HttpDelete("{id:int}"), Authorize(Roles = "Admin")]
    public async Task<IActionResult> Delete(int id, CancellationToken ct) =>
        await employees.DeleteAsync(id, ct) ? NoContent() : NotFound();
}
