using Microsoft.AspNetCore.Mvc;
using OrangeHRM.Core.Models;
using OrangeHRM.Core.Security;
using OrangeHRM.Core.Services;
using OrangeHRM.Entities;

namespace OrangeHRM.Api.Controllers;

/// <summary>Performance: KPI, review (self/supervisor/final evaluation), tracker &amp; log.</summary>
[ApiController]
[Route("api/performance")]
public class PerformanceController(IPerformanceService performance, IPerformanceTrackerService trackers, UserAccess access) : ControllerBase
{
    public record KpiRequest(int JobTitleId, string Indicator, int MinRating, int MaxRating, bool IsDefault);
    public record ReviewRequest(int EmpNumber, int SupervisorEmpNumber, DateTime WorkPeriodStart, DateTime WorkPeriodEnd, DateTime DueDate, bool Activate);
    public record EvaluationRequest(List<RatingInput>? Ratings, string? Comment, bool Complete);
    public record FinalRequest(string? FinalComment, decimal? FinalRate, DateTime? CompletedDate, bool Complete);
    public record TrackerRequest(int EmpNumber, string Name, List<int> Reviewers);
    public record LogRequest(string Log, string Comment, bool Positive);

    // ================================================================== KPI

    [HttpGet("kpis"), RequireScreen("searchKpi", "saveReview")]
    public Task<List<KpiListItem>> Kpis(int? jobTitleId, CancellationToken ct) => performance.GetKpisAsync(jobTitleId, ct);

    [HttpGet("kpis/{jobTitleId:int}"), RequireScreen("searchKpi", "saveReview")]
    public Task<List<Kpi>> GetKpis(int jobTitleId, CancellationToken ct) => performance.GetKpisByJobTitleAsync(jobTitleId, ct);

    [HttpPost("kpis"), RequireScreen(ScreenAccess.Create, "saveKpi")]
    public Task<Kpi> AddKpi(KpiRequest r, CancellationToken ct) => performance.SaveKpiAsync(0, r.JobTitleId, r.Indicator, r.MinRating, r.MaxRating, r.IsDefault, ct);

    [HttpPut("kpis/{id:long}"), RequireScreen(ScreenAccess.Update, "saveKpi")]
    public Task<Kpi> UpdateKpi(long id, KpiRequest r, CancellationToken ct) => performance.SaveKpiAsync(id, r.JobTitleId, r.Indicator, r.MinRating, r.MaxRating, r.IsDefault, ct);

    [HttpDelete("kpis"), RequireScreen(ScreenAccess.Delete, "searchKpi")]
    public async Task<IActionResult> DeleteKpis([FromQuery] List<long> ids, CancellationToken ct) => Ok(new { deleted = await performance.DeleteKpisAsync(ids, ct) });

    // ================================================================== Reviews

    /// <summary>mode: manage (Admin, semua) | employee (review dengan saya sebagai supervisor reviewer) | my (review saya).</summary>
    [HttpGet("reviews"), RequireScreen("myPerformanceReview", "searchPerformanceReview", "searchEvaluatePerformanceReview")]
    public async Task<ActionResult<List<ReviewListItem>>> GetReviews(string? mode, [FromQuery] ReviewSearch search, CancellationToken ct)
    {
        mode ??= await access.CanAsync("searchPerformanceReview") ? "manage" : await access.CanAsync("searchEvaluatePerformanceReview") ? "employee" : "my";
        switch (mode)
        {
            case "manage" when await access.CanAsync("searchPerformanceReview"):
                return await performance.SearchReviewsAsync(search, null, null, false, ct);
            case "employee" when await access.CanAsync("searchEvaluatePerformanceReview"):
                return await performance.SearchReviewsAsync(search, null, access.IsAdmin ? null : access.EmpNumber ?? -1, true, ct);
            case "my" when access.EmpNumber is int me:
                return await performance.SearchReviewsAsync(new ReviewSearch { IncludePast = true }, new[] { me }, null, true, ct);
            default:
                return Forbid();
        }
    }

    [HttpGet("reviews/{id:int}"), RequireScreen("myPerformanceReview", "reviewEvaluate", "reviewEvaluateByAdmin", "searchPerformanceReview")]
    public async Task<ActionResult<ReviewDetail>> GetReview(int id, CancellationToken ct)
    {
        var d = await performance.GetReviewAsync(id, ct);
        if (d is null) return NotFound();
        var (canView, isSelf, canSupervise) = RolesFor(d);
        if (!canView) return Forbid();
        // Employee hanya melihat penilaian supervisor & final setelah review selesai
        if (isSelf && !canSupervise && d.Review.StatusId != PerformanceReviewStatus.Completed)
            d = d with { Supervisor = d.Supervisor with { Ratings = Array.Empty<KpiRating>(), Comment = null }, FinalComment = null, FinalRate = null };
        return d;
    }

    [HttpPost("reviews"), RequireScreen(ScreenAccess.Create, "saveReview")]
    public async Task<ActionResult<PerformanceReview>> CreateReview(ReviewRequest r, CancellationToken ct)
    {
        if (!await access.ManagesAsync(r.EmpNumber)) return Forbid();
        return await performance.CreateReviewAsync(ToInput(r), r.Activate, ct);
    }

    [HttpPut("reviews/{id:int}"), RequireScreen(ScreenAccess.Update, "saveReview")]
    public async Task<ActionResult<PerformanceReview>> UpdateReview(int id, ReviewRequest r, CancellationToken ct)
    {
        if (!await access.ManagesAsync(r.EmpNumber)) return Forbid();
        return await performance.UpdateReviewAsync(id, ToInput(r), r.Activate, ct);
    }

    [HttpDelete("reviews"), RequireScreen(ScreenAccess.Delete, "searchPerformanceReview")]
    public async Task<IActionResult> DeleteReviews([FromQuery] List<int> ids, CancellationToken ct) => Ok(new { deleted = await performance.DeleteReviewsAsync(ids, ct) });

    [HttpPut("reviews/{id:int}/self"), RequireScreen("reviewEvaluate")]
    public async Task<IActionResult> SelfEvaluation(int id, EvaluationRequest r, CancellationToken ct)
    {
        var d = await performance.GetReviewAsync(id, ct);
        if (d is null) return NotFound();
        if (!RolesFor(d).IsSelf) return Forbid();
        await performance.SaveEvaluationAsync(id, Reviewer.GroupEmployee, r.Ratings ?? new(), r.Comment, r.Complete, ct);
        return NoContent();
    }

    [HttpPut("reviews/{id:int}/supervisor"), RequireScreen("reviewEvaluateByAdmin")]
    public async Task<IActionResult> SupervisorEvaluation(int id, EvaluationRequest r, CancellationToken ct)
    {
        var d = await performance.GetReviewAsync(id, ct);
        if (d is null) return NotFound();
        if (!RolesFor(d).CanSupervise) return Forbid();
        await performance.SaveEvaluationAsync(id, Reviewer.GroupSupervisor, r.Ratings ?? new(), r.Comment, r.Complete, ct);
        return NoContent();
    }

    [HttpPut("reviews/{id:int}/final"), RequireScreen("reviewEvaluateByAdmin")]
    public async Task<IActionResult> Final(int id, FinalRequest r, CancellationToken ct)
    {
        var d = await performance.GetReviewAsync(id, ct);
        if (d is null) return NotFound();
        if (!RolesFor(d).CanSupervise) return Forbid();
        await performance.FinalizeAsync(id, r.FinalComment, r.FinalRate, r.CompletedDate ?? DateTime.Today, r.Complete, ct);
        return NoContent();
    }

    // ================================================================== Trackers

    /// <summary>mode: manage (Admin) | employee (tracker dengan saya sebagai reviewer) | my (tracker saya).</summary>
    [HttpGet("trackers"), RequireScreen("viewPerformanceTracker", "viewEmployeePerformanceTrackerList", "viewMyPerformanceTrackerList")]
    public async Task<ActionResult<List<TrackerListItem>>> Trackers(string? mode, int? empNumber, CancellationToken ct)
    {
        if (mode == "my")
            return access.EmpNumber is int me ? await trackers.ListAsync(me, null, null, ct) : Forbid();
        if (mode == "employee")
            return await access.CanAsync("viewEmployeePerformanceTrackerList")
                ? await trackers.ListAsync(null, access.IsAdmin ? null : access.EmpNumber ?? -1, empNumber, ct) : Forbid();
        return await access.CanAsync("viewPerformanceTracker") ? await trackers.ListAsync(null, null, empNumber, ct) : Forbid();
    }

    [HttpPost("trackers"), RequireScreen(ScreenAccess.Create, "viewPerformanceTracker")]
    public async Task<ActionResult<TrackerDetail>> AddTracker(TrackerRequest r, CancellationToken ct) =>
        (await trackers.GetAsync((await trackers.SaveAsync(0, r.EmpNumber, r.Name, r.Reviewers, access.UserId, ct)).Id, ct))!;

    [HttpPut("trackers/{id:int}"), RequireScreen(ScreenAccess.Update, "viewPerformanceTracker")]
    public async Task<ActionResult<TrackerDetail>> UpdateTracker(int id, TrackerRequest r, CancellationToken ct) =>
        (await trackers.GetAsync((await trackers.SaveAsync(id, r.EmpNumber, r.Name, r.Reviewers, access.UserId, ct)).Id, ct))!;

    [HttpDelete("trackers"), RequireScreen(ScreenAccess.Delete, "viewPerformanceTracker")]
    public async Task<IActionResult> DeleteTrackers([FromQuery] List<int> ids, CancellationToken ct) => Ok(new { deleted = await trackers.DeleteAsync(ids, ct) });

    [HttpGet("trackers/{id:int}/logs"), RequireScreen("addPerformanceTrackerLog", "viewMyPerformanceTrackerList", "viewEmployeePerformanceTrackerList")]
    public async Task<ActionResult<List<TrackerLogItem>>> Logs(int id, CancellationToken ct)
    {
        var t = await trackers.GetAsync(id, ct);
        if (t is null) return NotFound();
        return (await TrackerRightsAsync(t)).CanView ? await trackers.GetLogsAsync(id, ct) : Forbid();
    }

    [HttpPost("trackers/{id:int}/logs"), RequireScreen("addPerformanceTrackerLog")]
    public Task<ActionResult<PerformanceTrackerLog>> AddLog(int id, LogRequest r, CancellationToken ct) => SaveLogAsync(id, 0, r, ct);

    [HttpPut("trackers/{id:int}/logs/{logId:int}"), RequireScreen("addPerformanceTrackerLog")]
    public Task<ActionResult<PerformanceTrackerLog>> UpdateLog(int id, int logId, LogRequest r, CancellationToken ct) => SaveLogAsync(id, logId, r, ct);

    [HttpDelete("trackers/{id:int}/logs/{logId:int}"), RequireScreen("addPerformanceTrackerLog")]
    public async Task<IActionResult> DeleteLog(int id, int logId, CancellationToken ct)
    {
        var entry = await trackers.GetLogAsync(logId, ct);
        if (entry is null || entry.TrackerId != id) return NotFound();
        if (!access.IsAdmin && entry.ReviewerEmpNumber != access.EmpNumber) return Forbid();
        await trackers.DeleteLogsAsync(new[] { logId }, ct);
        return NoContent();
    }

    private async Task<ActionResult<PerformanceTrackerLog>> SaveLogAsync(int id, int logId, LogRequest r, CancellationToken ct)
    {
        var t = await trackers.GetAsync(id, ct);
        if (t is null) return NotFound();
        if (!(await TrackerRightsAsync(t)).CanWrite || access.EmpNumber is not int me) return Forbid();
        if (logId != 0 && (await trackers.GetLogAsync(logId, ct))?.ReviewerEmpNumber != me) return Forbid();
        return await trackers.SaveLogAsync(logId, id, me, access.UserId, r.Log, r.Comment, r.Positive, ct);
    }

    // ================================================================== helpers

    private static PerformanceReviewInput ToInput(ReviewRequest r) => new()
    {
        EmpNumber = r.EmpNumber, SupervisorEmpNumber = r.SupervisorEmpNumber,
        WorkPeriodStart = r.WorkPeriodStart, WorkPeriodEnd = r.WorkPeriodEnd, DueDate = r.DueDate,
    };

    private (bool CanView, bool IsSelf, bool CanSupervise) RolesFor(ReviewDetail d)
    {
        var isSelf = d.Review.EmpNumber == access.EmpNumber;
        var isSup = d.Supervisor.EmpNumber is int s && s == access.EmpNumber;
        return (access.IsAdmin || isSup || (isSelf && d.Review.StatusId != PerformanceReviewStatus.Inactive),
            isSelf, !isSelf && (access.IsAdmin || isSup) && d.IsOpen);
    }

    private async Task<(bool CanView, bool CanWrite)> TrackerRightsAsync(TrackerDetail t)
    {
        var me = access.EmpNumber;
        var isOwner = me == t.EmpNumber;
        var isReviewer = me is int m && t.ReviewerEmpNumbers.Contains(m);
        return (access.IsAdmin || isOwner || isReviewer,
            !isOwner && me is not null && (isReviewer || access.IsAdmin) && await access.CanAsync("addPerformanceTrackerLog", ScreenAccess.Create));
    }
}
