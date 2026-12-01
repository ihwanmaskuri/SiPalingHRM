using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using OrangeHRM.Api.Infrastructure;
using OrangeHRM.Core.Models;
using OrangeHRM.Core.Services;
using OrangeHRM.Entities;

namespace OrangeHRM.Api.Controllers;

[ApiController]
[Route("api/performance")]
public class PerformanceController(IPerformanceService performance) : ControllerBase
{
    [HttpGet("kpis/{jobTitleId:int}")]
    public Task<List<Kpi>> GetKpis(int jobTitleId, CancellationToken ct) => performance.GetKpisByJobTitleAsync(jobTitleId, ct);

    [HttpGet("reviews")]
    public async Task<ActionResult<List<PerformanceReview>>> GetReviews(CancellationToken ct)
    {
        var isAdmin = User.IsAdmin();
        var emp = User.GetEmpNumber();
        if (!isAdmin && emp is null) return Forbid();
        return await performance.GetReviewsAsync(isAdmin ? null : emp, ct);
    }

    [HttpPost("reviews"), Authorize(Roles = "Admin")]
    public Task<PerformanceReview> CreateReview(PerformanceReviewInput input, CancellationToken ct) =>
        performance.CreateReviewAsync(input, ct);
}
