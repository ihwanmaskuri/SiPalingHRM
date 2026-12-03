using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using OrangeHRM.Core.Security;
using OrangeHRM.Core.Services;
using OrangeHRM.Web.Infrastructure;

namespace OrangeHRM.Web.Controllers;

public class TimesheetEditRow
{
    /// <summary>"projectId:activityId"</summary>
    public string? Key { get; set; }
    public decimal?[] Hours { get; set; } = new decimal?[7];
}

/// <summary>
/// Time → Timesheets. ESS: timesheet sendiri; Supervisor: timesheet bawahan; Admin: semua.
/// Approve/Reject oleh Supervisor/Admin (bukan diri sendiri), Reset hanya Admin.
/// </summary>
public class TimesheetController(ITimesheetService timesheets, IEmployeeService employees, UserAccess access) : Controller
{
    [RequireScreen("viewMyTimesheet")]
    public async Task<IActionResult> My(DateTime? date, CancellationToken ct)
    {
        if (access.EmpNumber is not int me) return View("NoEmployee");
        var ts = await timesheets.GetOrCreateAsync(me, date ?? DateTime.Today, ct);
        return await ShowAsync(ts, ct);
    }

    [RequireScreen("viewEmployeeTimesheet")]
    public async Task<IActionResult> Employee(int? empNumber, DateTime? date, string? state, CancellationToken ct)
    {
        if (empNumber is int emp)
        {
            if (!await access.ManagesAsync(emp)) return Forbid();
            var ts = await timesheets.GetOrCreateAsync(emp, date ?? DateTime.Today, ct);
            return await ShowAsync(ts, ct);
        }

        // Daftar timesheet bawahan; default: menunggu persetujuan
        state ??= "SUBMITTED";
        var scope = await access.VisibleEmployeesAsync(includeSelf: false);
        ViewBag.State = state;
        ViewBag.Employees = new SelectList((await employees.GetAllAsync(ct: ct, onlyEmpNumbers: scope))
            .Select(e => new { e.EmpNumber, Name = $"{e.FullName} ({e.EmployeeId})" }), "EmpNumber", "Name");
        return View("List", await timesheets.ListAsync(scope, state == "ALL" ? null : state, null, null, ct));
    }

    [RequireScreen("viewMyTimesheet", "viewEmployeeTimesheet")]
    public async Task<IActionResult> Edit(long id, CancellationToken ct)
    {
        var ts = await timesheets.GetAsync(id, ct);
        if (ts is null) return NotFound();
        if (!await CanAccessAsync(ts.EmpNumber)) return Forbid();
        if (!ts.CanModify) return RedirectToAction(nameof(Show), new { id });
        ViewBag.Options = (await timesheets.GetActivityOptionsAsync(ct)).Select(o => new SelectListItem(o.Label, $"{o.ProjectId}:{o.ActivityId}")).ToList();
        return View(ts);
    }

    [HttpPost, ValidateAntiForgeryToken, RequireScreen("viewMyTimesheet", "viewEmployeeTimesheet")]
    public async Task<IActionResult> Edit(long id, List<TimesheetEditRow>? rows, CancellationToken ct)
    {
        var owner = await timesheets.GetOwnerAsync(id, ct);
        if (owner is null) return NotFound();
        if (!await CanAccessAsync(owner.Value)) return Forbid();

        var parsed = (rows ?? new()).Where(r => !string.IsNullOrEmpty(r.Key)).Select(r =>
        {
            var parts = r.Key!.Split(':');
            return new TimesheetRow
            {
                ProjectId = int.TryParse(parts[0], out var p) ? p : 0,
                ActivityId = parts.Length > 1 && int.TryParse(parts[1], out var a) ? a : 0,
                Hours = r.Hours.Length >= 7 ? r.Hours : r.Hours.Concat(new decimal?[7 - r.Hours.Length]).ToArray(),
            };
        }).ToList();
        await timesheets.SaveRowsAsync(id, parsed, ct);
        TempData[Alerts.Success] = "Timesheet disimpan.";
        return RedirectToAction(nameof(Show), new { id });
    }

    [RequireScreen("viewMyTimesheet", "viewEmployeeTimesheet")]
    public async Task<IActionResult> Show(long id, CancellationToken ct)
    {
        var ts = await timesheets.GetAsync(id, ct);
        if (ts is null) return NotFound();
        if (!await CanAccessAsync(ts.EmpNumber)) return Forbid();
        return await ShowAsync(ts, ct);
    }

    [HttpPost, ValidateAntiForgeryToken, RequireScreen("viewMyTimesheet", "viewEmployeeTimesheet")]
    public async Task<IActionResult> Action(long id, string act, string? comment, CancellationToken ct)
    {
        var owner = await timesheets.GetOwnerAsync(id, ct);
        if (owner is null) return NotFound();
        var mine = owner == access.EmpNumber;
        var manages = !mine && await access.ManagesAsync(owner.Value) && await access.CanAsync("viewEmployeeTimesheet");

        switch (act)
        {
            case "submit" when mine || manages: await timesheets.SubmitAsync(id, User.GetUserId(), comment, ct); break;
            case "approve" when manages: await timesheets.ApproveAsync(id, User.GetUserId(), comment, ct); break;
            case "reject" when manages: await timesheets.RejectAsync(id, User.GetUserId(), comment, ct); break;
            case "reset" when manages && access.IsAdmin: await timesheets.ResetAsync(id, User.GetUserId(), comment, ct); break;
            default: return Forbid();
        }
        TempData[Alerts.Success] = act switch { "submit" => "Timesheet di-submit.", "approve" => "Timesheet disetujui.", "reject" => "Timesheet ditolak.", _ => "Timesheet di-reset." };
        return RedirectToAction(nameof(Show), new { id });
    }

    private async Task<IActionResult> ShowAsync(TimesheetView ts, CancellationToken ct)
    {
        var mine = ts.EmpNumber == access.EmpNumber;
        var manages = !mine && await access.ManagesAsync(ts.EmpNumber) && await access.CanAsync("viewEmployeeTimesheet");
        ViewBag.Mine = mine;
        ViewBag.Manages = manages;
        ViewBag.CanReset = manages && access.IsAdmin;
        return View("Show", ts);
    }

    private async Task<bool> CanAccessAsync(int empNumber) =>
        empNumber == access.EmpNumber ? await access.CanAsync("viewMyTimesheet")
            : await access.CanAsync("viewEmployeeTimesheet") && await access.ManagesAsync(empNumber);
}
