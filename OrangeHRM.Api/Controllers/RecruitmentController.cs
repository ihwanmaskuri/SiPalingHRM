using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using OrangeHRM.Core.Services;
using OrangeHRM.Entities;

namespace OrangeHRM.Api.Controllers;

[ApiController]
[Route("api/recruitment")]
[Authorize(Roles = "Admin")]
public class RecruitmentController(IRecruitmentService recruitment) : ControllerBase
{
    [HttpGet("vacancies")]
    public Task<List<JobVacancy>> GetVacancies(bool activeOnly = false, CancellationToken ct = default) =>
        recruitment.GetVacanciesAsync(activeOnly, ct);

    [HttpPost("vacancies")]
    public Task<JobVacancy> CreateVacancy(JobVacancy vacancy, CancellationToken ct) => recruitment.CreateVacancyAsync(vacancy, ct);

    [HttpGet("candidates")]
    public Task<List<JobCandidate>> GetCandidates(CancellationToken ct) => recruitment.GetCandidatesAsync(ct);
}
