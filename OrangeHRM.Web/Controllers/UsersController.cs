using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using OrangeHRM.Core;
using OrangeHRM.Core.Security;
using OrangeHRM.Core.Services;
using OrangeHRM.Entities;
using OrangeHRM.Web.Infrastructure;

namespace OrangeHRM.Web.Controllers;

/// <summary>Admin → User Management (ohrm_user).</summary>
public class UsersController(IUserService users, IEmployeeService employees, UserAccess access) : Controller
{
    [RequireScreen("viewSystemUsers")]
    public async Task<IActionResult> Index(string? userName, int? roleId, bool? enabled, CancellationToken ct)
    {
        ViewBag.UserName = userName;
        ViewBag.RoleId = roleId;
        ViewBag.Enabled = enabled;
        ViewBag.Roles = new SelectList(await users.GetAssignableRolesAsync(ct), nameof(UserRole.Id), nameof(UserRole.DisplayName), roleId);
        ViewBag.CanSave = await access.CanAsync("saveSystemUser");
        ViewBag.CanDelete = await access.CanAsync("deleteSystemUsers");
        ViewBag.CurrentUserId = User.GetUserId();
        return View(await users.GetUsersAsync(userName, roleId, enabled, ct));
    }

    [RequireScreen("saveSystemUser")]
    public async Task<IActionResult> Create(CancellationToken ct)
    {
        await LoadLookupsAsync(ct);
        return View("Edit", new UserInput { Enabled = true });
    }

    [RequireScreen("saveSystemUser")]
    public async Task<IActionResult> Edit(int id, CancellationToken ct)
    {
        var input = await users.GetForEditAsync(id, ct);
        if (input is null) return NotFound();
        await LoadLookupsAsync(ct);
        return View(input);
    }

    [HttpPost, ValidateAntiForgeryToken, RequireScreen("saveSystemUser")]
    public async Task<IActionResult> Save(UserInput input, CancellationToken ct)
    {
        if (ModelState.IsValid)
        {
            try
            {
                if (input.Id == 0) await users.CreateAsync(input, User.GetUserId(), ct);
                else await users.UpdateAsync(input, User.GetUserId(), ct);
                TempData[Alerts.Success] = $"User '{input.UserName}' berhasil disimpan.";
                return RedirectToAction(nameof(Index));
            }
            catch (BusinessRuleException ex)
            {
                ModelState.AddModelError(string.Empty, ex.Message);
            }
        }
        input.Password = input.ConfirmPassword = null;
        await LoadLookupsAsync(ct);
        return View("Edit", input);
    }

    [HttpPost, ValidateAntiForgeryToken, RequireScreen("deleteSystemUsers")]
    public async Task<IActionResult> Delete(int id, CancellationToken ct)
    {
        await users.DeleteAsync(id, User.GetUserId(), ct); // error -> BusinessRuleExceptionFilter
        TempData[Alerts.Success] = "User berhasil dihapus.";
        return RedirectToAction(nameof(Index));
    }

    private async Task LoadLookupsAsync(CancellationToken ct)
    {
        ViewBag.Roles = new SelectList(await users.GetAssignableRolesAsync(ct), nameof(UserRole.Id), nameof(UserRole.DisplayName));
        ViewBag.Employees = new SelectList(
            (await employees.GetAllAsync(includePast: true, ct: ct)).Select(e => new { e.EmpNumber, Name = $"{e.FullName} ({e.EmployeeId})" }),
            "EmpNumber", "Name");
        ViewBag.PasswordPolicy = await users.GetPasswordPolicyAsync(ct);
    }
}
