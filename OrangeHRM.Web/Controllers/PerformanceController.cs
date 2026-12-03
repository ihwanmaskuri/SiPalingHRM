using System.Globalization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using OrangeHRM.Core;
using OrangeHRM.Core.Models;
using OrangeHRM.Core.Security;
using OrangeHRM.Core.Services;
using OrangeHRM.Entities;
using OrangeHRM.Web.Infrastructure;

namespace OrangeHRM.Web.Controllers;

/// <summary>
/// Performance → Manage Reviews (Admin), Employee Reviews (supervisor reviewer), My Reviews (ESS),
/// halaman review: self evaluation, supervisor evaluation, final evaluation.
/// </summary>
public class PerformanceController(IPerformanceService performance, IEmployeeService employees, IAdminService admin,
    IOrganizationService org, UserAccess access) : Controller
{
    /// <param name="mode">manage | employee | my</param>
    [RequireScreen("myPerformanceReview", "searchPerformanceReview", "searchEvaluatePerformanceReview")]
    public async Task<IActionResult> Index(string? mode, ReviewSearch search, CancellationToken ct)
    {
        var canManage = await access.CanAsync("searchPerformanceReview");
        var canEvaluate = await access.CanAsync("searchEvaluatePerformanceReview");
        var canMy = await access.CanAsync("myPerformanceReview") && access.EmpNumber is not null;
        mode = mode switch
        {
            "manage" when canManage => "manage",
            "employee" when canEvaluate => "employee",
            "my" when canMy => "my",
            _ => canManage ? "manage" : canEvaluate ? "employee" : canMy ? "my" : null,
        };
        if (mode is null) return View("NoEmployee");

        List<ReviewListItem> list = mode switch
        {
            "manage" => await performance.SearchReviewsAsync(search, null, null, hideInactive: false, ct),
            "employee" => await performance.SearchReviewsAsync(search, null, access.IsAdmin ? null : access.EmpNumber ?? -1, hideInactive: true, ct),
            _ => await performance.SearchReviewsAsync(new ReviewSearch { IncludePast = true }, new[] { access.EmpNumber!.Value }, null, hideInactive: true, ct),
        };
        ViewBag.Mode = mode;
        ViewBag.Search = search;
        ViewBag.CanAdd = mode == "manage" && await access.CanAsync("saveReview", ScreenAccess.Create);
        ViewBag.CanDelete = mode == "manage" && await access.CanAsync("searchPerformanceReview", ScreenAccess.Delete);
        if (mode != "my") await LoadFiltersAsync(search, ct);
        return View(list);
    }

    [RequireScreen(ScreenAccess.Create, "saveReview")]
    public async Task<IActionResult> Create(CancellationToken ct)
    {
        var today = DateTime.Today;
        await LoadFormAsync(null, ct);
        return View("Edit", new PerformanceReviewInput
        {
            WorkPeriodStart = new DateTime(today.Year, 1, 1),
            WorkPeriodEnd = new DateTime(today.Year, 12, 31),
            DueDate = today.AddDays(14),
        });
    }

    [HttpPost, ValidateAntiForgeryToken, RequireScreen(ScreenAccess.Create, "saveReview")]
    public Task<IActionResult> Create(PerformanceReviewInput input, bool activate, CancellationToken ct) => SaveAsync(0, input, activate, ct);

    [RequireScreen(ScreenAccess.Update, "saveReview")]
    public async Task<IActionResult> Edit(int id, CancellationToken ct)
    {
        var d = await performance.GetReviewAsync(id, ct);
        if (d is null) return NotFound();
        if (d.Review.StatusId != PerformanceReviewStatus.Inactive) return RedirectToAction(nameof(Review), new { id });
        await LoadFormAsync(d.Review.EmpNumber, ct);
        ViewBag.Id = id;
        ViewBag.EmployeeName = d.Review.EmployeeName;
        return View(new PerformanceReviewInput
        {
            EmpNumber = d.Review.EmpNumber, SupervisorEmpNumber = d.Supervisor.EmpNumber,
            WorkPeriodStart = d.Review.PeriodStart, WorkPeriodEnd = d.Review.PeriodEnd, DueDate = d.Review.DueDate,
        });
    }

    [HttpPost, ValidateAntiForgeryToken, RequireScreen(ScreenAccess.Update, "saveReview")]
    public Task<IActionResult> Edit(int id, PerformanceReviewInput input, bool activate, CancellationToken ct) => SaveAsync(id, input, activate, ct);

    private async Task<IActionResult> SaveAsync(int id, PerformanceReviewInput input, bool activate, CancellationToken ct)
    {
        if (input.EmpNumber is int target && !await access.ManagesAsync(target)) return Forbid();
        if (ModelState.IsValid)
        {
            try
            {
                if (id == 0) await performance.CreateReviewAsync(input, activate, ct);
                else await performance.UpdateReviewAsync(id, input, activate, ct);
                TempData[Alerts.Success] = activate ? "Review disimpan dan diaktifkan." : "Review disimpan (Inactive).";
                return RedirectToAction(nameof(Index), new { mode = "manage" });
            }
            catch (BusinessRuleException ex)
            {
                ModelState.AddModelError(string.Empty, ex.Message);
            }
        }
        await LoadFormAsync(input.EmpNumber, ct);
        if (id != 0) ViewBag.Id = id;
        return View("Edit", input);
    }

    [HttpPost, ValidateAntiForgeryToken, RequireScreen(ScreenAccess.Delete, "searchPerformanceReview")]
    public async Task<IActionResult> Delete(List<int> ids, CancellationToken ct)
    {
        var n = await performance.DeleteReviewsAsync(ids, ct);
        TempData[Alerts.Success] = $"{n} review dihapus.";
        return RedirectToAction(nameof(Index), new { mode = "manage" });
    }

    /// <summary>JSON: supervisor aktif employee (untuk dropdown Supervisor Reviewer).</summary>
    [RequireScreen("saveReview")]
    public async Task<IActionResult> Supervisors(int empNumber, CancellationToken ct) =>
        await access.ManagesAsync(empNumber) ? Json(await performance.GetSupervisorsAsync(empNumber, ct)) : Forbid();

    [RequireScreen("searchKpi", "saveReview")]
    public async Task<IActionResult> Kpis(int jobTitleId, CancellationToken ct) =>
        Json(await performance.GetKpisByJobTitleAsync(jobTitleId, ct));

    // ------------------------------------------------------------------ review / evaluation

    [RequireScreen("myPerformanceReview", "reviewEvaluate", "reviewEvaluateByAdmin", "searchPerformanceReview")]
    public async Task<IActionResult> Review(int id, CancellationToken ct)
    {
        var d = await performance.GetReviewAsync(id, ct);
        if (d is null) return NotFound();
        var (canView, isSelf, canSupervise) = RolesFor(d);
        if (!canView) return Forbid();
        ViewBag.IsSelf = isSelf;
        ViewBag.CanSupervise = canSupervise;
        ViewBag.CanSelfEvaluate = isSelf && d.IsOpen && !d.Self.IsCompleted && await access.CanAsync("reviewEvaluate");
        // Employee baru boleh melihat penilaian supervisor &amp; final setelah review Completed
        ViewBag.ShowSupervisor = canSupervise || d.Review.StatusId == PerformanceReviewStatus.Completed;
        return View(d);
    }

    [HttpPost, ValidateAntiForgeryToken, RequireScreen("reviewEvaluate", "reviewEvaluateByAdmin")]
    public async Task<IActionResult> Evaluate(int id, string who, List<RatingInput>? ratings, string? comment, bool complete, CancellationToken ct)
    {
        var d = await performance.GetReviewAsync(id, ct);
        if (d is null) return NotFound();
        var (_, isSelf, canSupervise) = RolesFor(d);
        var group = who == "self" ? Reviewer.GroupEmployee : Reviewer.GroupSupervisor;
        if (group == Reviewer.GroupEmployee && !(isSelf && await access.CanAsync("reviewEvaluate"))) return Forbid();
        if (group == Reviewer.GroupSupervisor && !canSupervise) return Forbid();
        await performance.SaveEvaluationAsync(id, group, ratings ?? new(), comment, complete, ct);
        TempData[Alerts.Success] = complete ? "Penilaian diselesaikan." : "Penilaian disimpan.";
        return RedirectToAction(nameof(Review), new { id });
    }

    [HttpPost, ValidateAntiForgeryToken, RequireScreen("reviewEvaluateByAdmin")]
    public async Task<IActionResult> Finalize(int id, string? finalComment, string? finalRate, DateTime? completedDate, bool complete, CancellationToken ct)
    {
        var d = await performance.GetReviewAsync(id, ct);
        if (d is null) return NotFound();
        if (!RolesFor(d).CanSupervise) return Forbid();
        decimal? rate = null;
        if (!string.IsNullOrWhiteSpace(finalRate))
        {
            if (!decimal.TryParse(finalRate.Replace(',', '.'), NumberStyles.Number, CultureInfo.InvariantCulture, out var r))
                throw new BusinessRuleException("Final rating harus berupa angka.");
            rate = r;
        }
        await performance.FinalizeAsync(id, finalComment, rate, completedDate ?? DateTime.Today, complete, ct);
        TempData[Alerts.Success] = complete ? "Review selesai (Completed)." : "Final evaluation disimpan.";
        return RedirectToAction(nameof(Review), new { id });
    }

    // ------------------------------------------------------------------ helpers

    /// <summary>Admin: semua; supervisor reviewer: review bawahannya; employee: review miliknya (bukan Inactive).</summary>
    private (bool CanView, bool IsSelf, bool CanSupervise) RolesFor(ReviewDetail d)
    {
        var isSelf = d.Review.EmpNumber == access.EmpNumber;
        var isSup = d.Supervisor.EmpNumber is int s && s == access.EmpNumber;
        var canSupervise = !isSelf && (access.IsAdmin || isSup) && d.IsOpen;
        var canView = access.IsAdmin || isSup || (isSelf && d.Review.StatusId != PerformanceReviewStatus.Inactive);
        return (canView, isSelf, canSupervise);
    }

    private async Task LoadFormAsync(int? selected, CancellationToken ct)
    {
        var scope = await access.VisibleEmployeesAsync(includeSelf: false);
        ViewBag.Employees = new SelectList(
            (await employees.GetAllAsync(ct: ct, onlyEmpNumbers: scope)).Select(e => new { e.EmpNumber, Name = $"{e.FullName} ({e.JobTitle?.Title ?? "tanpa job title"})" }),
            "EmpNumber", "Name", selected);
        ViewBag.Supervisors = selected is int emp ? await performance.GetSupervisorsAsync(emp, ct) : new List<EmployeeOption>();
    }

    private async Task LoadFiltersAsync(ReviewSearch s, CancellationToken ct)
    {
        ViewBag.Employees = new SelectList((await employees.GetAllAsync(includePast: true, ct: ct, onlyEmpNumbers: await access.VisibleEmployeesAsync(includeSelf: false)))
            .Select(e => new { e.EmpNumber, Name = e.FullName }), "EmpNumber", "Name", s.EmpNumber);
        ViewBag.JobTitles = new SelectList(await admin.GetActiveJobTitlesAsync(ct), nameof(JobTitle.Id), nameof(JobTitle.Title), s.JobTitleId);
        ViewBag.Subunits = new SelectList((await org.GetSubunitTreeAsync(ct)).Select(n => new { n.Id, Name = new string(' ', n.Level * 3) + n.Name }), "Id", "Name", s.SubunitId);
        ViewBag.Statuses = new SelectList(new[] { 1, 2, 3, 4 }.Select(i => new { Id = i, Name = PerformanceReviewStatus.Name(i) }), "Id", "Name", s.StatusId);
    }
}
