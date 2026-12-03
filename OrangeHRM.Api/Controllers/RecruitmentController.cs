using Microsoft.AspNetCore.Mvc;
using OrangeHRM.Core.Security;
using OrangeHRM.Core.Services;
using OrangeHRM.Entities;

namespace OrangeHRM.Api.Controllers;

[ApiController]
[Route("api/recruitment")]
public class RecruitmentController(IRecruitmentService recruitment) : ControllerBase
{
    [HttpGet("vacancies"), RequireScreen("viewJobVacancy", "viewCandidates")]
    public Task<List<JobVacancy>> GetVacancies(bool activeOnly = false, CancellationToken ct = default) =>
        recruitment.GetVacanciesAsync(activeOnly, ct);

    [HttpPost("vacancies"), RequireScreen("addJobVacancy")]
    public Task<JobVacancy> CreateVacancy(JobVacancy vacancy, CancellationToken ct) => recruitment.CreateVacancyAsync(vacancy, ct);

    [HttpGet("candidates"), RequireScreen("viewCandidates")]
    public Task<List<JobCandidate>> GetCandidates(CancellationToken ct) => recruitment.GetCandidatesAsync(ct);
}
