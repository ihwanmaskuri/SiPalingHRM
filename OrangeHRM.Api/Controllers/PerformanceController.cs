using Microsoft.AspNetCore.Mvc;
using OrangeHRM.Core.Models;
using OrangeHRM.Core.Security;
using OrangeHRM.Core.Services;
using OrangeHRM.Entities;

namespace OrangeHRM.Api.Controllers;

[ApiController]
[Route("api/performance")]
public class PerformanceController(IPerformanceService performance, UserAccess access) : ControllerBase
{
    [HttpGet("kpis/{jobTitleId:int}"), RequireScreen("searchKpi", "saveReview")]
    public Task<List<Kpi>> GetKpis(int jobTitleId, CancellationToken ct) => performance.GetKpisByJobTitleAsync(jobTitleId, ct);

    /// <summary>Admin: semua; Supervisor: bawahan + sendiri; ESS: sendiri.</summary>
    [HttpGet("reviews"), RequireScreen("myPerformanceReview", "searchPerformanceReview", "searchEvaluatePerformanceReview")]
    public async Task<ActionResult<List<PerformanceReview>>> GetReviews(CancellationToken ct)
    {
        IReadOnlyCollection<int>? scope;
        if (access.IsAdmin && await access.CanAsync("searchPerformanceReview")) scope = null;
        else if (await access.CanAsync("searchEvaluatePerformanceReview")) scope = await access.VisibleEmployeesAsync(includeSelf: true);
        else if (access.EmpNumber is int me) scope = new[] { me };
        else return Forbid();
        return await performance.GetReviewsAsync(scope, ct);
    }

    [HttpPost("reviews"), RequireScreen("saveReview")]
    public async Task<ActionResult<PerformanceReview>> CreateReview(PerformanceReviewInput input, CancellationToken ct)
    {
        if (input.EmpNumber is int target && !await access.ManagesAsync(target)) return Forbid();
        return await performance.CreateReviewAsync(input, ct);
    }
}
