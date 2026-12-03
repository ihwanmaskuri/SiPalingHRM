using Microsoft.AspNetCore.Mvc;
using OrangeHRM.Core;
using OrangeHRM.Core.Security;
using OrangeHRM.Core.Services;
using OrangeHRM.Entities;

namespace OrangeHRM.Api.Controllers;

/// <summary>Recruitment: vacancy, kandidat (+ resume), alur status sampai hire, riwayat.</summary>
[ApiController]
[Route("api/recruitment")]
public class RecruitmentController(IRecruitmentService recruitment, UserAccess access) : ControllerBase
{
    public record VacancyRequest(string Name, int JobTitleId, int? HiringManagerId, string? Description, int? NumberOfPositions, bool Active = true, bool PublishedInFeed = false);
    /// <param name="Action">2 Shortlist, 3 Reject, 4 Schedule Interview, 5 Interview Passed, 6 Interview Failed, 7 Offer Job, 8 Offer Declined, 9 Hire.</param>
    /// <param name="Note">Catatan (opsional).</param>
    /// <param name="Interview">Wajib untuk aksi 4.</param>
    public record ActionRequest(int Action, string? Note, InterviewRequest? Interview);
    /// <param name="Name">Judul interview.</param>
    /// <param name="Date">Tanggal interview.</param>
    /// <param name="Time">Jam interview (HH:mm).</param>
    /// <param name="InterviewerEmpNumbers">1–5 interviewer.</param>
    public record InterviewRequest(string Name, DateTime Date, TimeSpan? Time, List<int> InterviewerEmpNumbers);

    private int? Scope => access.IsAdmin ? null : access.EmpNumber ?? -1;

    // ================================================================== Vacancies

    [HttpGet("vacancies"), RequireScreen("viewJobVacancy", "viewCandidates")]
    public Task<List<VacancyListItem>> GetVacancies([FromQuery] VacancySearch search, CancellationToken ct) => recruitment.SearchVacanciesAsync(search, ct);

    [HttpGet("vacancies/{id:int}"), RequireScreen("viewJobVacancy")]
    public async Task<ActionResult<JobVacancy>> GetVacancy(int id, CancellationToken ct) =>
        await recruitment.GetVacancyAsync(id, ct) is { } v ? v : NotFound();

    [HttpPost("vacancies"), RequireScreen(ScreenAccess.Create, "addJobVacancy")]
    public Task<JobVacancy> CreateVacancy(VacancyRequest r, CancellationToken ct) => recruitment.CreateVacancyAsync(ToVacancy(0, r), ct);

    [HttpPut("vacancies/{id:int}"), RequireScreen(ScreenAccess.Update, "addJobVacancy")]
    public Task<JobVacancy> UpdateVacancy(int id, VacancyRequest r, CancellationToken ct) => recruitment.UpdateVacancyAsync(ToVacancy(id, r), ct);

    /// <summary>Tutup (active=false) atau buka kembali vacancy.</summary>
    [HttpPut("vacancies/{id:int}/status"), RequireScreen(ScreenAccess.Update, "addJobVacancy")]
    public async Task<IActionResult> SetVacancyStatus(int id, bool active, CancellationToken ct)
    {
        await recruitment.SetVacancyActiveAsync(id, active, ct);
        return NoContent();
    }

    [HttpDelete("vacancies"), RequireScreen(ScreenAccess.Delete, "deleteJobVacancy")]
    public async Task<IActionResult> DeleteVacancies([FromQuery] List<int> ids, CancellationToken ct) =>
        Ok(new { deleted = await recruitment.DeleteVacanciesAsync(ids, ct) });

    // ================================================================== Candidates

    /// <summary>Admin: semua; Hiring Manager/Interviewer: kandidat yang terkait dengannya.</summary>
    [HttpGet("candidates"), RequireScreen("viewCandidates")]
    public Task<List<CandidateListItem>> GetCandidates([FromQuery] CandidateSearch search, CancellationToken ct) =>
        recruitment.SearchCandidatesAsync(search, Scope, ct);

    [HttpGet("candidates/{id:int}"), RequireScreen("viewCandidates")]
    public async Task<IActionResult> GetCandidate(int id, CancellationToken ct)
    {
        if (!await recruitment.CanAccessCandidateAsync(id, Scope, ct)) return Forbid();
        var d = await recruitment.GetCandidateAsync(id, ct);
        if (d is null) return NotFound();
        var roles = await recruitment.GetWorkflowRolesAsync(id, access.EmpNumber, access.IsAdmin, ct);
        return Ok(new
        {
            d.Candidate, d.Application, Vacancy = d.Vacancy is null ? null : new { d.Vacancy.Id, d.Vacancy.Name, d.Vacancy.Status },
            d.HiringManager, d.Resume, d.Interviews,
            History = await access.CanAsync("candidateHistory") ? d.History : null,
            AllowedActions = await recruitment.GetAllowedActionsAsync(id, roles, ct),
        });
    }

    /// <summary>multipart/form-data: field kandidat + file "resume" (opsional).</summary>
    [HttpPost("candidates"), RequireScreen(ScreenAccess.Create, "addCandidate")]
    public async Task<ActionResult<JobCandidate>> CreateCandidate([FromForm] CandidateInput input, IFormFile? resume, CancellationToken ct) =>
        await recruitment.SaveCandidateAsync(0, input, await ReadAsync(resume, ct), false, access.EmpNumber, ct);

    [HttpPut("candidates/{id:int}"), RequireScreen(ScreenAccess.Update, "addCandidate")]
    public async Task<ActionResult<JobCandidate>> UpdateCandidate(int id, [FromForm] CandidateInput input, IFormFile? resume, [FromForm] bool removeResume, CancellationToken ct)
    {
        if (!await recruitment.CanAccessCandidateAsync(id, Scope, ct)) return Forbid();
        return await recruitment.SaveCandidateAsync(id, input, await ReadAsync(resume, ct), removeResume, access.EmpNumber, ct);
    }

    [HttpDelete("candidates"), RequireScreen(ScreenAccess.Delete, "deleteCandidateVacancies")]
    public async Task<IActionResult> DeleteCandidates([FromQuery] List<int> ids, CancellationToken ct)
    {
        foreach (var id in ids)
            if (!await recruitment.CanAccessCandidateAsync(id, Scope, ct)) return Forbid();
        return Ok(new { deleted = await recruitment.DeleteCandidatesAsync(ids, ct) });
    }

    [HttpGet("candidates/{id:int}/resume"), RequireScreen("viewCandidates")]
    public async Task<IActionResult> Resume(int id, CancellationToken ct)
    {
        if (!await recruitment.CanAccessCandidateAsync(id, Scope, ct)) return Forbid();
        var a = await recruitment.GetResumeAsync(id, ct);
        return a?.FileContent is null ? NotFound() : File(a.FileContent, "application/octet-stream", a.FileName);
    }

    /// <summary>Ubah status kandidat sesuai workflow. Hire mengembalikan empNumber employee baru.</summary>
    [HttpPost("candidates/{id:int}/actions"), RequireScreen("changeCandidateVacancyStatus")]
    public async Task<IActionResult> PerformAction(int id, ActionRequest r, CancellationToken ct)
    {
        if (!await recruitment.CanAccessCandidateAsync(id, Scope, ct)) return Forbid();
        var roles = await recruitment.GetWorkflowRolesAsync(id, access.EmpNumber, access.IsAdmin, ct);
        var interview = r.Interview is null ? null : new InterviewInput(r.Interview.Name, r.Interview.Date, r.Interview.Time, r.Interview.InterviewerEmpNumbers ?? new());
        var emp = await recruitment.PerformActionAsync(id, r.Action, r.Note, access.EmpNumber, roles, interview, ct);
        return Ok(new { status = RecruitmentAction.ResultingStatus(r.Action), employeeEmpNumber = emp });
    }

    private static JobVacancy ToVacancy(int id, VacancyRequest r) => new()
    {
        Id = id, Name = r.Name, JobTitleId = r.JobTitleId, HiringManagerId = r.HiringManagerId, Description = r.Description,
        NumberOfPositions = r.NumberOfPositions, Status = r.Active, PublishedInFeed = r.PublishedInFeed,
    };

    private static async Task<UploadedFile?> ReadAsync(IFormFile? file, CancellationToken ct)
    {
        if (file is null || file.Length == 0) return null;
        if (file.Length > RecruitmentService.MaxResumeBytes) throw new BusinessRuleException("Ukuran resume maksimal 1 MB.");
        using var ms = new MemoryStream();
        await file.CopyToAsync(ms, ct);
        return new UploadedFile(file.FileName, file.ContentType, ms.ToArray());
    }
}
