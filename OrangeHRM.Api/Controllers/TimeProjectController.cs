using Microsoft.AspNetCore.Mvc;
using OrangeHRM.Core.Security;
using OrangeHRM.Core.Services;
using OrangeHRM.Entities;

namespace OrangeHRM.Api.Controllers;

/// <summary>Time → Project Info: customers, projects, activities.</summary>
[ApiController]
[Route("api/time")]
public class TimeProjectController(ITimeProjectService projects, UserAccess access) : ControllerBase
{
    public record CustomerRequest(string Name, string? Description);
    public record ProjectRequest(int CustomerId, string Name, string? Description, List<int>? AdminEmpNumbers);
    public record ActivityRequest(string Name);
    public record CopyRequest(int FromProjectId, List<int>? ActivityIds);

    [HttpGet("customers"), RequireScreen("viewCustomers", "viewProjects")]
    public Task<List<Customer>> Customers(CancellationToken ct) => projects.GetCustomersAsync(ct);

    [HttpPost("customers"), RequireScreen("addCustomer")]
    public Task<Customer> AddCustomer(CustomerRequest r, CancellationToken ct) => projects.SaveCustomerAsync(0, r.Name, r.Description, ct);

    [HttpPut("customers/{id:int}"), RequireScreen("addCustomer")]
    public Task<Customer> UpdateCustomer(int id, CustomerRequest r, CancellationToken ct) => projects.SaveCustomerAsync(id, r.Name, r.Description, ct);

    [HttpDelete("customers/{id:int}"), RequireScreen("deleteCustomer")]
    public async Task<IActionResult> DeleteCustomer(int id, CancellationToken ct)
    {
        await projects.DeleteCustomerAsync(id, ct);
        return NoContent();
    }

    /// <summary>Admin: semua project; ProjectAdmin: project yang di-admin-nya.</summary>
    [HttpGet("projects"), RequireScreen("viewProjects")]
    public Task<List<ProjectListItem>> Projects(int? customerId, string? name, CancellationToken ct) =>
        projects.GetProjectsAsync(customerId, name, access.IsAdmin ? null : access.EmpNumber ?? -1, ct);

    [HttpGet("projects/{id:int}"), RequireScreen("viewProjects")]
    public async Task<ActionResult<Project>> Project(int id, CancellationToken ct)
    {
        if (!await CanManageAsync(id, ct)) return Forbid();
        var p = await projects.GetProjectAsync(id, ct);
        return p is null ? NotFound() : p;
    }

    [HttpPost("projects"), RequireScreen("saveProject")]
    public async Task<ActionResult<Project>> AddProject(ProjectRequest r, CancellationToken ct)
    {
        if (!access.IsAdmin) return Forbid();
        return await projects.SaveProjectAsync(0, r.CustomerId, r.Name, r.Description, r.AdminEmpNumbers ?? new(), ct);
    }

    [HttpPut("projects/{id:int}"), RequireScreen("saveProject")]
    public async Task<ActionResult<Project>> UpdateProject(int id, ProjectRequest r, CancellationToken ct)
    {
        if (!access.IsAdmin) return Forbid();
        return await projects.SaveProjectAsync(id, r.CustomerId, r.Name, r.Description, r.AdminEmpNumbers ?? new(), ct);
    }

    [HttpDelete("projects/{id:int}"), RequireScreen("deleteProject")]
    public async Task<IActionResult> DeleteProject(int id, CancellationToken ct)
    {
        await projects.DeleteProjectAsync(id, ct);
        return NoContent();
    }

    [HttpGet("projects/{id:int}/activities"), RequireScreen("viewProjects", "viewMyTimesheet", "viewEmployeeTimesheet")]
    public Task<List<ProjectActivity>> Activities(int id, CancellationToken ct) => projects.GetActivitiesAsync(id, ct);

    [HttpPost("projects/{id:int}/activities"), RequireScreen("addProjectActivity")]
    public async Task<ActionResult<ProjectActivity>> AddActivity(int id, ActivityRequest r, CancellationToken ct)
    {
        if (!await CanManageAsync(id, ct)) return Forbid();
        return await projects.SaveActivityAsync(id, 0, r.Name, ct);
    }

    [HttpPut("projects/{id:int}/activities/{activityId:int}"), RequireScreen("addProjectActivity")]
    public async Task<ActionResult<ProjectActivity>> UpdateActivity(int id, int activityId, ActivityRequest r, CancellationToken ct)
    {
        if (!await CanManageAsync(id, ct)) return Forbid();
        return await projects.SaveActivityAsync(id, activityId, r.Name, ct);
    }

    [HttpDelete("projects/{id:int}/activities/{activityId:int}"), RequireScreen("deleteProjectActivity")]
    public async Task<IActionResult> DeleteActivity(int id, int activityId, CancellationToken ct)
    {
        if (!await CanManageAsync(id, ct)) return Forbid();
        await projects.DeleteActivityAsync(id, activityId, ct);
        return NoContent();
    }

    [HttpPost("projects/{id:int}/activities/copy"), RequireScreen("addProjectActivity")]
    public async Task<IActionResult> Copy(int id, CopyRequest r, CancellationToken ct)
    {
        if (!await CanManageAsync(id, ct)) return Forbid();
        return Ok(new { copied = await projects.CopyActivitiesAsync(r.FromProjectId, id, r.ActivityIds, ct) });
    }

    private async Task<bool> CanManageAsync(int projectId, CancellationToken ct) =>
        access.IsAdmin || (access.EmpNumber is int e && await projects.IsProjectAdminAsync(projectId, e, ct));
}
