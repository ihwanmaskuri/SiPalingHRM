using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using OrangeHRM.Core.Security;
using OrangeHRM.Core.Services;
using OrangeHRM.Entities;
using OrangeHRM.Web.Infrastructure;

namespace OrangeHRM.Web.Controllers;

/// <summary>Leave → Entitlements: jatah cuti &amp; saldo. Admin/Supervisor: employee yang dikelola; ESS: milik sendiri.</summary>
public class LeaveEntitlementController(ILeaveEntitlementService entitlements, ILeavePeriodService periods,
    ILeaveService leave, IEmployeeService employees, UserAccess access) : Controller
{
    [RequireScreen("viewLeaveEntitlements", "viewMyLeaveEntitlements")]
    public async Task<IActionResult> Index(int? empNumber, long? leaveTypeId, DateTime? period, CancellationToken ct)
    {
        var canOthers = await access.CanAsync("viewLeaveEntitlements");
        if (!canOthers || empNumber == access.EmpNumber) empNumber = access.EmpNumber;
        if (empNumber is int e && e != access.EmpNumber && !await access.ManagesAsync(e)) return Forbid();

        var p = await periods.GetPeriodAsync(period ?? DateTime.Today, ct);
        IReadOnlyCollection<int>? scope = empNumber is int one ? new[] { one } : await access.VisibleEmployeesAsync(includeSelf: false);

        ViewBag.Period = p;
        ViewBag.Periods = (await periods.GetPeriodsAsync(ct)).Select(x => new SelectListItem(x.ToString(), x.Start.ToString("yyyy-MM-dd"), x.Start == p.Start)).ToList();
        ViewBag.LeaveTypes = new SelectList(await leave.GetActiveLeaveTypesAsync(ct), nameof(LeaveType.Id), nameof(LeaveType.Name), leaveTypeId);
        ViewBag.EmpNumber = empNumber;
        ViewBag.CanOthers = canOthers;
        ViewBag.CanAdd = await access.CanAsync("addLeaveEntitlement");
        ViewBag.CanEdit = await access.CanAsync("editLeaveEntitlement");
        ViewBag.CanDelete = await access.CanAsync("deleteLeaveEntitlements");
        if (canOthers)
            ViewBag.Employees = new SelectList(
                (await employees.GetAllAsync(ct: ct, onlyEmpNumbers: await access.VisibleEmployeesAsync(includeSelf: true)))
                    .Select(x => new { x.EmpNumber, Name = $"{x.FullName} ({x.EmployeeId})" }), "EmpNumber", "Name", empNumber);
        ViewBag.Balances = empNumber is int b ? await entitlements.GetBalancesAsync(b, p.Start, ct) : null;

        return View(await entitlements.GetEntitlementsAsync(scope, leaveTypeId, p, ct));
    }

    [RequireScreen("addLeaveEntitlement")]
    public async Task<IActionResult> Edit(long? id, int? empNumber, CancellationToken ct)
    {
        LeaveEntitlement model;
        if (id is long eid)
        {
            if (!await access.CanAsync("editLeaveEntitlement")) return Forbid();
            model = await entitlements.GetAsync(eid, ct) ?? throw new OrangeHRM.Core.BusinessRuleException("Entitlement tidak ditemukan.");
            if (!await access.ManagesAsync(model.EmpNumber)) return Forbid();
        }
        else model = new LeaveEntitlement { EmpNumber = empNumber ?? 0 };

        await LoadAsync(model, ct);
        return View(model);
    }

    [HttpPost, ValidateAntiForgeryToken, RequireScreen("addLeaveEntitlement")]
    public async Task<IActionResult> Save(long id, int empNumber, long leaveTypeId, DateTime period, decimal days, string? note, CancellationToken ct)
    {
        if (id > 0 && !await access.CanAsync("editLeaveEntitlement")) return Forbid();
        if (!await access.ManagesAsync(empNumber)) return Forbid();
        var p = await periods.GetPeriodAsync(period, ct);
        var saved = await entitlements.SaveAsync(id, empNumber, leaveTypeId, p, days, note, User.GetUserId(), ct);
        TempData[Alerts.Success] = $"Entitlement disimpan: {saved.NoOfDays:0.##} hari.";
        return RedirectToAction(nameof(Index), new { empNumber, leaveTypeId, period = p.Start.ToString("yyyy-MM-dd") });
    }

    [HttpPost, ValidateAntiForgeryToken, RequireScreen("deleteLeaveEntitlements")]
    public async Task<IActionResult> Delete(long id, CancellationToken ct)
    {
        var e = await entitlements.GetAsync(id, ct);
        if (e is null) return NotFound();
        if (!await access.ManagesAsync(e.EmpNumber)) return Forbid();
        await entitlements.DeleteAsync(id, ct);
        TempData[Alerts.Success] = "Entitlement dihapus.";
        return RedirectToAction(nameof(Index), new { empNumber = e.EmpNumber });
    }

    private async Task LoadAsync(LeaveEntitlement model, CancellationToken ct)
    {
        var current = await periods.GetPeriodAsync(model.Id > 0 ? model.FromDate : DateTime.Today, ct);
        ViewBag.Periods = (await periods.GetPeriodsAsync(ct)).Select(x => new SelectListItem(x.ToString(), x.Start.ToString("yyyy-MM-dd"), x.Start == current.Start)).ToList();
        ViewBag.LeaveTypes = new SelectList(await leave.GetActiveLeaveTypesAsync(ct), nameof(LeaveType.Id), nameof(LeaveType.Name), model.LeaveTypeId);
        ViewBag.Employees = new SelectList(
            (await employees.GetAllAsync(ct: ct, onlyEmpNumbers: await access.VisibleEmployeesAsync(includeSelf: true)))
                .Select(x => new { x.EmpNumber, Name = $"{x.FullName} ({x.EmployeeId})" }), "EmpNumber", "Name", model.EmpNumber);
    }
}
