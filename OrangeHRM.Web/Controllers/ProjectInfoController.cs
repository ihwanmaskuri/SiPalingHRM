using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using OrangeHRM.Core.Security;
using OrangeHRM.Core.Services;
using OrangeHRM.Entities;
using OrangeHRM.Web.Infrastructure;

namespace OrangeHRM.Web.Controllers;

/// <summary>
/// Time → Project Info. Admin: kelola customer &amp; semua project. ProjectAdmin: lihat project yang
/// di-admin-nya dan kelola activity-nya.
/// </summary>
public class ProjectInfoController(ITimeProjectService projects, IEmployeeService employees, UserAccess access) : Controller
{
    // ---------------- Customers ----------------
    [RequireScreen("viewCustomers")]
    public async Task<IActionResult> Customers(int? edit, CancellationToken ct)
    {
        var list = await projects.GetCustomersAsync(ct);
        ViewBag.Edit = list.FirstOrDefault(c => c.Id == edit) ?? new Customer();
        ViewBag.CanSave = await access.CanAsync("addCustomer");
        ViewBag.CanDelete = await access.CanAsync("deleteCustomer");
        return View(list);
    }

    [HttpPost, ValidateAntiForgeryToken, RequireScreen("addCustomer")]
    public async Task<IActionResult> SaveCustomer(int id, string name, string? description, CancellationToken ct)
    {
        var c = await projects.SaveCustomerAsync(id, name, description, ct);
        TempData[Alerts.Success] = $"Customer '{c.Name}' disimpan.";
        return RedirectToAction(nameof(Customers));
    }

    [HttpPost, ValidateAntiForgeryToken, RequireScreen("deleteCustomer")]
    public async Task<IActionResult> DeleteCustomer(int id, CancellationToken ct)
    {
        await projects.DeleteCustomerAsync(id, ct);
        TempData[Alerts.Success] = "Customer dihapus.";
        return RedirectToAction(nameof(Customers));
    }

    // ---------------- Projects ----------------
    [RequireScreen("viewProjects")]
    public async Task<IActionResult> Projects(int? customerId, string? name, CancellationToken ct)
    {
        int? onlyAdminOf = access.IsAdmin ? null : access.EmpNumber ?? -1;
        ViewBag.CustomerId = customerId;
        ViewBag.Name = name;
        ViewBag.Customers = new SelectList(await projects.GetCustomersAsync(ct), nameof(Customer.Id), nameof(Customer.Name), customerId);
        ViewBag.CanAdd = access.IsAdmin && await access.CanAsync("saveProject");
        ViewBag.CanDelete = await access.CanAsync("deleteProject");
        return View(await projects.GetProjectsAsync(customerId, name, onlyAdminOf, ct));
    }

    [RequireScreen("viewProjects")]
    public async Task<IActionResult> Project(int? id, CancellationToken ct)
    {
        Project model;
        if (id is int pid)
        {
            model = await projects.GetProjectAsync(pid, ct) ?? throw new OrangeHRM.Core.BusinessRuleException("Project tidak ditemukan.");
            if (!await CanManageAsync(pid, ct)) return Forbid();
        }
        else
        {
            if (!access.IsAdmin || !await access.CanAsync("saveProject")) return Forbid();
            model = new Project();
        }

        ViewBag.CanEditDetails = access.IsAdmin && await access.CanAsync("saveProject");
        ViewBag.CanAddActivity = await access.CanAsync("addProjectActivity");
        ViewBag.CanDeleteActivity = await access.CanAsync("deleteProjectActivity");
        ViewBag.Customers = new SelectList(await projects.GetCustomersAsync(ct), nameof(Customer.Id), nameof(Customer.Name), model.CustomerId);
        ViewBag.Employees = (await employees.GetAllAsync(ct: ct)).Select(e => new SelectListItem($"{e.FullName} ({e.EmployeeId})", e.EmpNumber.ToString(),
            model.Admins.Any(a => a.EmpNumber == e.EmpNumber))).ToList();
        ViewBag.OtherProjects = new SelectList((await projects.GetProjectsAsync(ct: ct)).Where(p => p.Id != model.Id)
            .Select(p => new { p.Id, Name = $"{p.CustomerName} - {p.Name}" }), "Id", "Name");
        return View(model);
    }

    [HttpPost, ValidateAntiForgeryToken, RequireScreen("saveProject")]
    public async Task<IActionResult> SaveProject(int id, int customerId, string name, string? description, int[]? admins, CancellationToken ct)
    {
        if (!access.IsAdmin) return Forbid();
        var p = await projects.SaveProjectAsync(id, customerId, name, description, admins ?? Array.Empty<int>(), ct);
        TempData[Alerts.Success] = $"Project '{p.Name}' disimpan.";
        return RedirectToAction(nameof(Project), new { id = p.Id });
    }

    [HttpPost, ValidateAntiForgeryToken, RequireScreen("deleteProject")]
    public async Task<IActionResult> DeleteProject(int id, CancellationToken ct)
    {
        await projects.DeleteProjectAsync(id, ct);
        TempData[Alerts.Success] = "Project dihapus.";
        return RedirectToAction(nameof(Projects));
    }

    // ---------------- Activities ----------------
    [HttpPost, ValidateAntiForgeryToken, RequireScreen("addProjectActivity")]
    public async Task<IActionResult> SaveActivity(int projectId, int activityId, string name, CancellationToken ct)
    {
        if (!await CanManageAsync(projectId, ct)) return Forbid();
        await projects.SaveActivityAsync(projectId, activityId, name, ct);
        TempData[Alerts.Success] = "Activity disimpan.";
        return RedirectToAction(nameof(Project), new { id = projectId });
    }

    [HttpPost, ValidateAntiForgeryToken, RequireScreen("deleteProjectActivity")]
    public async Task<IActionResult> DeleteActivity(int projectId, int activityId, CancellationToken ct)
    {
        if (!await CanManageAsync(projectId, ct)) return Forbid();
        await projects.DeleteActivityAsync(projectId, activityId, ct);
        TempData[Alerts.Success] = "Activity dihapus.";
        return RedirectToAction(nameof(Project), new { id = projectId });
    }

    [HttpPost, ValidateAntiForgeryToken, RequireScreen("addProjectActivity")]
    public async Task<IActionResult> CopyActivities(int projectId, int fromProjectId, CancellationToken ct)
    {
        if (!await CanManageAsync(projectId, ct)) return Forbid();
        var n = await projects.CopyActivitiesAsync(fromProjectId, projectId, null, ct);
        TempData[Alerts.Success] = $"{n} activity disalin.";
        return RedirectToAction(nameof(Project), new { id = projectId });
    }

    private async Task<bool> CanManageAsync(int projectId, CancellationToken ct) =>
        access.IsAdmin || (access.EmpNumber is int e && await projects.IsProjectAdminAsync(projectId, e, ct));
}
