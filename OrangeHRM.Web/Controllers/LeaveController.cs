using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using OrangeHRM.Core;
using OrangeHRM.Core.Services;
using OrangeHRM.Entities;
using OrangeHRM.Web.Infrastructure;
using OrangeHRM.Web.Models;

namespace OrangeHRM.Web.Controllers;

public class LeaveController(ILeaveService leave, IEmployeeService employees) : Controller
{
    /// <summary>Admin melihat semua pengajuan (bisa approve/reject); user lain hanya miliknya.</summary>
    public async Task<IActionResult> Index(CancellationToken ct)
    {
        var isAdmin = User.IsAdmin();
        var empNumber = User.GetEmpNumber();
        if (!isAdmin && empNumber is null) return View("NoEmployee");

        ViewBag.IsAdmin = isAdmin;
        return View(await leave.GetRequestsAsync(isAdmin ? null : empNumber, canApprove: isAdmin, ct));
    }

    public async Task<IActionResult> Apply(CancellationToken ct)
    {
        if (!User.IsAdmin() && User.GetEmpNumber() is null) return View("NoEmployee");
        await LoadLookupsAsync(ct);
        return View(new LeaveApplyViewModel
        {
            FromDate = DateTime.Today,
            ToDate = DateTime.Today,
            EmpNumber = User.GetEmpNumber(),
        });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Apply(LeaveApplyViewModel model, CancellationToken ct)
    {
        // Non-admin selalu mengajukan untuk dirinya sendiri, apa pun yang dikirim form.
        var empNumber = User.IsAdmin() ? model.EmpNumber ?? User.GetEmpNumber() : User.GetEmpNumber();
        if (empNumber is null) ModelState.AddModelError(nameof(model.EmpNumber), "Employee wajib dipilih.");

        if (ModelState.IsValid)
        {
            try
            {
                await leave.ApplyAsync(empNumber!.Value, model, User.GetUserId(), ct);
                TempData[Alerts.Success] = "Pengajuan cuti berhasil dikirim.";
                return RedirectToAction(nameof(Index));
            }
            catch (BusinessRuleException ex)
            {
                ModelState.AddModelError(string.Empty, ex.Message);
            }
        }
        await LoadLookupsAsync(ct);
        return View(model);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Cancel(long id, CancellationToken ct)
    {
        int? owner = User.IsAdmin() ? null : User.GetEmpNumber() ?? -1;
        if (!await leave.CancelAsync(id, owner, ct)) return NotFound();
        TempData[Alerts.Success] = "Cuti berhasil dibatalkan.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost, ValidateAntiForgeryToken, Authorize(Roles = AppClaims.AdminRole)]
    public async Task<IActionResult> Approve(long id, CancellationToken ct)
    {
        if (!await leave.ApproveAsync(id, ct)) return NotFound();
        TempData[Alerts.Success] = "Cuti disetujui.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost, ValidateAntiForgeryToken, Authorize(Roles = AppClaims.AdminRole)]
    public async Task<IActionResult> Reject(long id, CancellationToken ct)
    {
        if (!await leave.RejectAsync(id, ct)) return NotFound();
        TempData[Alerts.Success] = "Cuti ditolak.";
        return RedirectToAction(nameof(Index));
    }

    private async Task LoadLookupsAsync(CancellationToken ct)
    {
        ViewBag.LeaveTypes = new SelectList(await leave.GetActiveLeaveTypesAsync(ct), nameof(LeaveType.Id), nameof(LeaveType.Name));
        if (User.IsAdmin())
            ViewBag.Employees = new SelectList(
                (await employees.GetAllAsync(ct: ct)).Select(e => new { e.EmpNumber, Name = $"{e.FullName} ({e.EmployeeId})" }),
                "EmpNumber", "Name");
    }
}
