using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using OrangeHRM.Core;
using OrangeHRM.Core.Security;
using OrangeHRM.Core.Services;
using OrangeHRM.Web.Infrastructure;

namespace OrangeHRM.Web.Controllers;

/// <summary>
/// Performance Trackers. Admin: kelola tracker (Configure → Trackers). Reviewer: Employee Trackers + tulis log.
/// Employee: My Trackers (baca log).
/// </summary>
public class TrackerController(IPerformanceTrackerService trackers, IEmployeeService employees, UserAccess access) : Controller
{
    public class TrackerForm
    {
        public int Id { get; set; }
        public int? EmpNumber { get; set; }
        public string? Name { get; set; }
        public List<int> Reviewers { get; set; } = new();
    }

    [RequireScreen("viewPerformanceTracker")]
    public async Task<IActionResult> Index(int? empNumber, CancellationToken ct)
    {
        ViewBag.Employees = await EmployeesAsync(empNumber, true, ct);
        ViewBag.Mode = "manage";
        return View("List", await trackers.ListAsync(null, null, empNumber, ct));
    }

    [RequireScreen("viewMyPerformanceTrackerList")]
    public async Task<IActionResult> My(CancellationToken ct)
    {
        if (access.EmpNumber is not int me) return View("NoEmployee");
        ViewBag.Mode = "my";
        return View("List", await trackers.ListAsync(me, null, null, ct));
    }

    [RequireScreen("viewEmployeePerformanceTrackerList")]
    public async Task<IActionResult> Employee(int? empNumber, CancellationToken ct)
    {
        ViewBag.Mode = "employee";
        ViewBag.Employees = await EmployeesAsync(empNumber, true, ct);
        int? reviewer = access.IsAdmin ? null : access.EmpNumber ?? -1;
        return View("List", await trackers.ListAsync(null, reviewer, empNumber, ct));
    }

    [RequireScreen(ScreenAccess.Create, "viewPerformanceTracker")]
    public async Task<IActionResult> Edit(int? id, CancellationToken ct)
    {
        var form = new TrackerForm();
        if (id is int tid)
        {
            var t = await trackers.GetAsync(tid, ct);
            if (t is null) return NotFound();
            form = new TrackerForm { Id = t.Id, EmpNumber = t.EmpNumber, Name = t.Name, Reviewers = t.ReviewerEmpNumbers.ToList() };
        }
        ViewBag.Employees = await EmployeesAsync(form.EmpNumber, false, ct);
        ViewBag.AllEmployees = await EmployeesAsync(null, false, ct);
        return View(form);
    }

    [HttpPost, ValidateAntiForgeryToken, RequireScreen(ScreenAccess.Create, "viewPerformanceTracker")]
    public async Task<IActionResult> Edit(TrackerForm form, CancellationToken ct)
    {
        try
        {
            if (form.EmpNumber is not int emp) throw new BusinessRuleException("Employee wajib dipilih.");
            await trackers.SaveAsync(form.Id, emp, form.Name ?? "", form.Reviewers, access.UserId, ct);
            TempData[Alerts.Success] = "Tracker disimpan.";
            return RedirectToAction(nameof(Index));
        }
        catch (BusinessRuleException ex)
        {
            ModelState.AddModelError(string.Empty, ex.Message);
            ViewBag.Employees = await EmployeesAsync(form.EmpNumber, false, ct);
            ViewBag.AllEmployees = await EmployeesAsync(null, false, ct);
            return View(form);
        }
    }

    [HttpPost, ValidateAntiForgeryToken, RequireScreen(ScreenAccess.Delete, "viewPerformanceTracker")]
    public async Task<IActionResult> Delete(List<int> ids, CancellationToken ct)
    {
        TempData[Alerts.Success] = $"{await trackers.DeleteAsync(ids, ct)} tracker dihapus.";
        return RedirectToAction(nameof(Index));
    }

    // ------------------------------------------------------------------ logs

    [RequireScreen("addPerformanceTrackerLog", "viewMyPerformanceTrackerList", "viewEmployeePerformanceTrackerList")]
    public async Task<IActionResult> Logs(int id, int? editLog, CancellationToken ct)
    {
        var t = await trackers.GetAsync(id, ct);
        if (t is null) return NotFound();
        var (canView, canWrite) = await RightsAsync(t, ct);
        if (!canView) return Forbid();
        ViewBag.CanWrite = canWrite;
        ViewBag.Me = access.EmpNumber;
        ViewBag.IsAdmin = access.IsAdmin;
        ViewBag.Logs = await trackers.GetLogsAsync(id, ct);
        ViewBag.EditLog = editLog is int lid ? await trackers.GetLogAsync(lid, ct) : null;
        return View(t);
    }

    [HttpPost, ValidateAntiForgeryToken, RequireScreen("addPerformanceTrackerLog")]
    public async Task<IActionResult> SaveLog(int id, int logId, string? log, string? comment, bool positive, CancellationToken ct)
    {
        var t = await trackers.GetAsync(id, ct);
        if (t is null) return NotFound();
        if (!(await RightsAsync(t, ct)).CanWrite || access.EmpNumber is not int me) return Forbid();
        if (logId != 0 && (await trackers.GetLogAsync(logId, ct))?.ReviewerEmpNumber != me) return Forbid(); // hanya penulis log
        await trackers.SaveLogAsync(logId, id, me, access.UserId, log ?? "", comment ?? "", positive, ct);
        TempData[Alerts.Success] = "Log disimpan.";
        return RedirectToAction(nameof(Logs), new { id });
    }

    [HttpPost, ValidateAntiForgeryToken, RequireScreen("addPerformanceTrackerLog")]
    public async Task<IActionResult> DeleteLog(int id, int logId, CancellationToken ct)
    {
        var entry = await trackers.GetLogAsync(logId, ct);
        if (entry is null || entry.TrackerId != id) return NotFound();
        if (!access.IsAdmin && entry.ReviewerEmpNumber != access.EmpNumber) return Forbid();
        await trackers.DeleteLogsAsync(new[] { logId }, ct);
        TempData[Alerts.Success] = "Log dihapus.";
        return RedirectToAction(nameof(Logs), new { id });
    }

    /// <summary>Lihat: Admin, pemilik tracker, reviewer. Tulis log: reviewer (atau Admin), bukan pemilik.</summary>
    private async Task<(bool CanView, bool CanWrite)> RightsAsync(TrackerDetail t, CancellationToken ct)
    {
        var me = access.EmpNumber;
        var isOwner = me == t.EmpNumber;
        var isReviewer = me is int m && t.ReviewerEmpNumbers.Contains(m);
        var canView = access.IsAdmin || isOwner || isReviewer;
        var canWrite = !isOwner && me is not null && (isReviewer || access.IsAdmin) && await access.CanAsync("addPerformanceTrackerLog", ScreenAccess.Create);
        return (canView, canWrite);
    }

    private async Task<SelectList> EmployeesAsync(int? selected, bool includePast, CancellationToken ct) =>
        new((await employees.GetAllAsync(includePast: includePast, ct: ct)).Select(e => new { e.EmpNumber, Name = e.FullName }), "EmpNumber", "Name", selected);
}
