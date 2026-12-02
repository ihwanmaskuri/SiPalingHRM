using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using OrangeHRM.Core;
using OrangeHRM.Core.Security;
using OrangeHRM.Core.Services;
using OrangeHRM.Entities;
using OrangeHRM.Web.Infrastructure;
using OrangeHRM.Web.Models;

namespace OrangeHRM.Web.Controllers;

/// <summary>
/// Leave. "My Leave" (viewMyLeaveList) = cuti sendiri; "Leave List" (viewLeaveList) = Admin semua employee,
/// Supervisor bawahannya. Approve/reject hanya oleh Admin atau atasan employee tsb.
/// </summary>
public class LeaveController(ILeaveService leave, IEmployeeService employees, ILeaveEntitlementService entitlements,
    UserAccess access) : Controller
{
    [RequireScreen("viewLeaveList", "viewMyLeaveList")]
    public async Task<IActionResult> Index(string? scope, CancellationToken ct)
    {
        var canTeam = await access.CanAsync("viewLeaveList");
        var canMy = await access.CanAsync("viewMyLeaveList") && access.EmpNumber is not null;
        var team = scope == "team" ? canTeam : scope == "my" ? !canMy && canTeam : canTeam;

        ViewBag.Scope = team ? "team" : "my";
        ViewBag.CanTeam = canTeam;
        ViewBag.CanMy = canMy;
        ViewBag.CanApply = await access.CanAnyAsync("applyLeave", "assignLeave");

        if (!team && access.EmpNumber is null) return View("NoEmployee");

        var managed = access.IsAdmin ? null : (await access.SubordinatesAsync()).ToHashSet();
        bool CanApprove(int emp) => emp != access.EmpNumber && (managed is null || managed.Contains(emp));

        IReadOnlyCollection<int>? emps = team ? await access.VisibleEmployeesAsync(includeSelf: false) : new[] { access.EmpNumber!.Value };
        var canChangeStatus = await access.CanAsync("changeLeaveStatus");
        return View(await leave.GetRequestsAsync(emps, e => team && canChangeStatus && CanApprove(e), ct));
    }

    [RequireScreen("applyLeave", "assignLeave")]
    public async Task<IActionResult> Apply(CancellationToken ct)
    {
        await LoadLookupsAsync(ct);
        return View(new LeaveApplyViewModel { FromDate = DateTime.Today, ToDate = DateTime.Today, EmpNumber = access.EmpNumber });
    }

    [HttpPost, ValidateAntiForgeryToken, RequireScreen("applyLeave", "assignLeave")]
    public async Task<IActionResult> Apply(LeaveApplyViewModel model, CancellationToken ct)
    {
        var empNumber = model.EmpNumber ?? access.EmpNumber;
        if (empNumber is null)
            ModelState.AddModelError(nameof(model.EmpNumber), "Employee wajib dipilih.");
        else if (empNumber == access.EmpNumber ? !await access.CanAsync("applyLeave")
                 : !(await access.CanAsync("assignLeave") && await access.ManagesAsync(empNumber.Value)))
            return Forbid();

        if (ModelState.IsValid)
        {
            try
            {
                await leave.ApplyAsync(empNumber!.Value, model, User.GetUserId(), ct);
                TempData[Alerts.Success] = empNumber == access.EmpNumber ? "Pengajuan cuti berhasil dikirim." : "Cuti berhasil di-assign.";
                return RedirectToAction(nameof(Index), new { scope = empNumber == access.EmpNumber ? "my" : "team" });
            }
            catch (BusinessRuleException ex)
            {
                ModelState.AddModelError(string.Empty, ex.Message);
            }
        }
        await LoadLookupsAsync(ct);
        return View(model);
    }

    [HttpPost, ValidateAntiForgeryToken, RequireScreen("changeLeaveStatus")]
    public async Task<IActionResult> Cancel(long id, CancellationToken ct)
    {
        var owner = await leave.GetRequestOwnerAsync(id, ct);
        if (owner is null) return NotFound();
        if (owner != access.EmpNumber && !await access.ManagesAsync(owner.Value)) return Forbid();

        await leave.CancelAsync(id, ownerEmpNumber: null, ct);
        TempData[Alerts.Success] = "Cuti berhasil dibatalkan.";
        return RedirectToAction(nameof(Index), new { scope = owner == access.EmpNumber ? "my" : "team" });
    }

    [HttpPost, ValidateAntiForgeryToken, RequireScreen("changeLeaveStatus")]
    public Task<IActionResult> Approve(long id, CancellationToken ct) => ChangeStatusAsync(id, approve: true, ct);

    [HttpPost, ValidateAntiForgeryToken, RequireScreen("changeLeaveStatus")]
    public Task<IActionResult> Reject(long id, CancellationToken ct) => ChangeStatusAsync(id, approve: false, ct);

    private async Task<IActionResult> ChangeStatusAsync(long id, bool approve, CancellationToken ct)
    {
        var owner = await leave.GetRequestOwnerAsync(id, ct);
        if (owner is null) return NotFound();
        if (owner == access.EmpNumber || !await access.ManagesAsync(owner.Value)) return Forbid();

        if (approve) await leave.ApproveAsync(id, ct); else await leave.RejectAsync(id, ct);
        TempData[Alerts.Success] = approve ? "Cuti disetujui." : "Cuti ditolak.";
        return RedirectToAction(nameof(Index), new { scope = "team" });
    }

    /// <summary>Detail pengajuan: per hari + komentar; approve/reject/cancel per hari.</summary>
    [RequireScreen("viewLeaveRequest")]
    public async Task<IActionResult> Detail(long id, CancellationToken ct)
    {
        var owner = await leave.GetRequestOwnerAsync(id, ct);
        if (owner is null) return NotFound();
        var mine = owner == access.EmpNumber;
        if (!mine && !await access.ManagesAsync(owner.Value)) return Forbid();

        var detail = await leave.GetRequestDetailAsync(id, ct);
        if (detail is null) return NotFound();
        var canChange = await access.CanAsync("changeLeaveStatus");
        ViewBag.CanApprove = canChange && !mine && await access.ManagesAsync(owner.Value);
        ViewBag.CanCancel = canChange;
        ViewBag.Scope = mine ? "my" : "team";
        return View(detail);
    }

    [HttpPost, ValidateAntiForgeryToken, RequireScreen("changeLeaveStatus")]
    public async Task<IActionResult> DayAction(long requestId, int leaveId, string dayAction, CancellationToken ct)
    {
        var owner = await leave.GetLeaveOwnerAsync(leaveId, ct);
        if (owner is null) return NotFound();
        var mine = owner == access.EmpNumber;
        var allowed = dayAction == "cancel"
            ? mine || await access.ManagesAsync(owner.Value)
            : !mine && await access.ManagesAsync(owner.Value);
        if (!allowed) return Forbid();

        await leave.ChangeLeaveDayAsync(leaveId, dayAction, ct);
        TempData[Alerts.Success] = "Status hari cuti diperbarui.";
        return RedirectToAction(nameof(Detail), new { id = requestId });
    }

    [HttpPost, ValidateAntiForgeryToken, RequireScreen("viewLeaveRequest")]
    public async Task<IActionResult> Comment(long requestId, int? leaveId, string comment, CancellationToken ct)
    {
        var owner = await leave.GetRequestOwnerAsync(requestId, ct);
        if (owner is null) return NotFound();
        if (owner != access.EmpNumber && !await access.ManagesAsync(owner.Value)) return Forbid();

        if (leaveId is int lid)
        {
            if (await leave.GetLeaveOwnerAsync(lid, ct) != owner) return BadRequest();
            await leave.AddLeaveCommentAsync(lid, comment, User.GetUserId(), access.EmpNumber, ct);
        }
        else await leave.AddRequestCommentAsync(requestId, comment, User.GetUserId(), access.EmpNumber, ct);
        TempData[Alerts.Success] = "Komentar ditambahkan.";
        return RedirectToAction(nameof(Detail), new { id = requestId });
    }

    private async Task LoadLookupsAsync(CancellationToken ct)
    {
        ViewBag.LeaveTypes = new SelectList(await leave.GetActiveLeaveTypesAsync(ct), nameof(LeaveType.Id), nameof(LeaveType.Name));
        ViewBag.CanAssign = await access.CanAsync("assignLeave");
        ViewBag.CanApplySelf = await access.CanAsync("applyLeave") && access.EmpNumber is not null;
        ViewBag.Balances = access.EmpNumber is int me
            ? await entitlements.GetBalancesAsync(me, DateTime.Today, ct)
            : new List<LeaveBalance>();
        if (ViewBag.CanAssign == true)
        {
            var scope = await access.VisibleEmployeesAsync(includeSelf: true);
            ViewBag.Employees = new SelectList(
                (await employees.GetAllAsync(ct: ct, onlyEmpNumbers: scope)).Select(e => new { e.EmpNumber, Name = $"{e.FullName} ({e.EmployeeId})" }),
                "EmpNumber", "Name");
        }
    }
}
