using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using OrangeHRM.Core;
using OrangeHRM.Core.Security;
using OrangeHRM.Core.Services;
using OrangeHRM.Entities;
using OrangeHRM.Web.Infrastructure;

namespace OrangeHRM.Web.Controllers;

/// <summary>
/// Recruitment → Candidates &amp; Vacancies. Admin: semua; Hiring Manager: kandidat vacancy-nya;
/// Interviewer: kandidat yang di-interview-nya. Alur status mengikuti ohrm_workflow_state_machine workflow 2.
/// </summary>
public class RecruitmentController(IRecruitmentService recruitment, IAdminService admin, IEmployeeService employees, UserAccess access) : Controller
{
    private int? Scope => access.IsAdmin ? null : access.EmpNumber ?? -1;

    // ================================================================== Candidates

    [RequireScreen("viewCandidates", "viewJobVacancy")]
    public async Task<IActionResult> Index(CandidateSearch search, CancellationToken ct)
    {
        if (!await access.CanAsync("viewCandidates")) return RedirectToAction(nameof(Vacancies));
        ViewBag.Search = search;
        ViewBag.CanAdd = await access.CanAsync("addCandidate", ScreenAccess.Create);
        ViewBag.CanDelete = await access.CanAsync("deleteCandidateVacancies", ScreenAccess.Delete);
        await LoadFiltersAsync(search.JobTitleId, search.VacancyId, search.HiringManagerId, ct);
        return View(await recruitment.SearchCandidatesAsync(search, Scope, ct));
    }

    [RequireScreen(ScreenAccess.Create, "addCandidate")]
    public async Task<IActionResult> AddCandidate(CancellationToken ct)
    {
        await LoadVacanciesAsync(null, ct);
        return View("CandidateEdit", new CandidateInput { DateOfApplication = DateTime.Today });
    }

    [HttpPost, ValidateAntiForgeryToken, RequireScreen(ScreenAccess.Create, "addCandidate")]
    public async Task<IActionResult> AddCandidate(CandidateInput input, IFormFile? resume, CancellationToken ct)
    {
        try
        {
            var c = await recruitment.SaveCandidateAsync(0, input, await ReadAsync(resume, ct), false, access.EmpNumber, ct);
            TempData[Alerts.Success] = "Kandidat ditambahkan.";
            return RedirectToAction(nameof(Candidate), new { id = c.Id });
        }
        catch (BusinessRuleException ex)
        {
            ModelState.AddModelError(string.Empty, ex.Message);
            await LoadVacanciesAsync(input.VacancyId, ct);
            return View("CandidateEdit", input);
        }
    }

    [RequireScreen(ScreenAccess.Update, "addCandidate")]
    public async Task<IActionResult> EditCandidate(int id, CancellationToken ct)
    {
        if (!await recruitment.CanAccessCandidateAsync(id, Scope, ct)) return Forbid();
        var d = await recruitment.GetCandidateAsync(id, ct);
        if (d is null) return NotFound();
        var c = d.Candidate;
        ViewBag.Id = id;
        ViewBag.Resume = d.Resume;
        ViewBag.Hired = d.Application?.Status == RecruitmentStatus.Hired;
        await LoadVacanciesAsync(d.Application?.VacancyId, ct);
        return View("CandidateEdit", new CandidateInput
        {
            FirstName = c.FirstName, MiddleName = c.MiddleName, LastName = c.LastName, Email = c.Email, ContactNumber = c.ContactNumber,
            VacancyId = d.Application?.VacancyId, Keywords = c.Keywords, Comment = c.Comment, DateOfApplication = c.DateOfApplication,
            ConsentToKeepData = c.ConsentToKeepData,
        });
    }

    [HttpPost, ValidateAntiForgeryToken, RequireScreen(ScreenAccess.Update, "addCandidate")]
    public async Task<IActionResult> EditCandidate(int id, CandidateInput input, IFormFile? resume, bool removeResume, CancellationToken ct)
    {
        if (!await recruitment.CanAccessCandidateAsync(id, Scope, ct)) return Forbid();
        try
        {
            await recruitment.SaveCandidateAsync(id, input, await ReadAsync(resume, ct), removeResume, access.EmpNumber, ct);
            TempData[Alerts.Success] = "Data kandidat disimpan.";
            return RedirectToAction(nameof(Candidate), new { id });
        }
        catch (BusinessRuleException ex)
        {
            ModelState.AddModelError(string.Empty, ex.Message);
            var d = await recruitment.GetCandidateAsync(id, ct);
            ViewBag.Id = id;
            ViewBag.Resume = d?.Resume;
            ViewBag.Hired = d?.Application?.Status == RecruitmentStatus.Hired;
            await LoadVacanciesAsync(input.VacancyId, ct);
            return View("CandidateEdit", input);
        }
    }

    [RequireScreen("viewCandidates")]
    public async Task<IActionResult> Candidate(int id, CancellationToken ct)
    {
        if (!await recruitment.CanAccessCandidateAsync(id, Scope, ct)) return Forbid();
        var d = await recruitment.GetCandidateAsync(id, ct);
        if (d is null) return NotFound();
        var roles = await recruitment.GetWorkflowRolesAsync(id, access.EmpNumber, access.IsAdmin, ct);
        ViewBag.Actions = await access.CanAsync("changeCandidateVacancyStatus")
            ? await recruitment.GetAllowedActionsAsync(id, roles, ct) : new List<int>();
        ViewBag.CanEdit = await access.CanAsync("addCandidate", ScreenAccess.Update);
        ViewBag.CanHistory = await access.CanAsync("candidateHistory");
        ViewBag.Employees = new SelectList((await employees.GetAllAsync(ct: ct)).Select(e => new { e.EmpNumber, Name = e.FullName }), "EmpNumber", "Name");
        return View(d);
    }

    [HttpPost, ValidateAntiForgeryToken, RequireScreen("changeCandidateVacancyStatus")]
    public async Task<IActionResult> Action(int id, int act, string? note, string? interviewName, DateTime? interviewDate, TimeSpan? interviewTime,
        List<int>? interviewers, CancellationToken ct)
    {
        if (!await recruitment.CanAccessCandidateAsync(id, Scope, ct)) return Forbid();
        var roles = await recruitment.GetWorkflowRolesAsync(id, access.EmpNumber, access.IsAdmin, ct);
        var interview = act == RecruitmentAction.ScheduleInterview
            ? new InterviewInput(interviewName, interviewDate, interviewTime, interviewers ?? new())
            : null;
        var emp = await recruitment.PerformActionAsync(id, act, note, access.EmpNumber, roles, interview, ct);
        if (emp is int newEmp)
        {
            TempData[Alerts.Success] = "Kandidat di-hire dan dibuat sebagai employee baru. Lengkapi data employee di PIM.";
            if (await access.ManagesAsync(newEmp) && await access.CanAsync("viewEmployeeList"))
                return RedirectToAction("Details", "Employee", new { id = newEmp });
        }
        TempData[Alerts.Success] = $"Status kandidat: {RecruitmentAction.ResultingStatus(act)}.";
        return RedirectToAction(nameof(Candidate), new { id });
    }

    [RequireScreen("viewCandidates")]
    public async Task<IActionResult> Resume(int id, CancellationToken ct)
    {
        if (!await recruitment.CanAccessCandidateAsync(id, Scope, ct)) return Forbid();
        var a = await recruitment.GetResumeAsync(id, ct);
        if (a?.FileContent is null) return NotFound();
        return File(a.FileContent, "application/octet-stream", a.FileName);
    }

    [HttpPost, ValidateAntiForgeryToken, RequireScreen(ScreenAccess.Delete, "deleteCandidateVacancies")]
    public async Task<IActionResult> DeleteCandidates(List<int> ids, CancellationToken ct)
    {
        foreach (var id in ids)
            if (!await recruitment.CanAccessCandidateAsync(id, Scope, ct)) return Forbid();
        TempData[Alerts.Success] = $"{await recruitment.DeleteCandidatesAsync(ids, ct)} kandidat dihapus.";
        return RedirectToAction(nameof(Index));
    }

    // ================================================================== Vacancies (Admin)

    [RequireScreen("viewJobVacancy")]
    public async Task<IActionResult> Vacancies(VacancySearch search, CancellationToken ct)
    {
        ViewBag.Search = search;
        await LoadFiltersAsync(search.JobTitleId, null, search.HiringManagerId, ct);
        return View(await recruitment.SearchVacanciesAsync(search, ct));
    }

    [RequireScreen(ScreenAccess.Create, "addJobVacancy")]
    public async Task<IActionResult> Create(CancellationToken ct)
    {
        await LoadLookupsAsync(null, ct);
        return View("VacancyEdit", new JobVacancy { Status = true, NumberOfPositions = 1 });
    }

    [HttpPost, ValidateAntiForgeryToken, RequireScreen(ScreenAccess.Create, "addJobVacancy")]
    public Task<IActionResult> Create(JobVacancy vacancy, CancellationToken ct) => SaveVacancyAsync(vacancy, ct);

    [RequireScreen(ScreenAccess.Update, "addJobVacancy")]
    public async Task<IActionResult> EditVacancy(int id, CancellationToken ct)
    {
        var v = await recruitment.GetVacancyAsync(id, ct);
        if (v is null) return NotFound();
        await LoadLookupsAsync(v, ct);
        return View("VacancyEdit", v);
    }

    [HttpPost, ValidateAntiForgeryToken, RequireScreen(ScreenAccess.Update, "addJobVacancy")]
    public Task<IActionResult> EditVacancy(int id, JobVacancy vacancy, CancellationToken ct)
    {
        vacancy.Id = id;
        return SaveVacancyAsync(vacancy, ct);
    }

    private async Task<IActionResult> SaveVacancyAsync(JobVacancy vacancy, CancellationToken ct)
    {
        ModelState.Remove(nameof(JobVacancy.JobTitle));
        ModelState.Remove(nameof(JobVacancy.HiringManager));
        if (vacancy.JobTitleId <= 0) ModelState.AddModelError(nameof(vacancy.JobTitleId), "Job title wajib dipilih.");
        if (ModelState.IsValid)
        {
            try
            {
                if (vacancy.Id == 0) await recruitment.CreateVacancyAsync(vacancy, ct);
                else await recruitment.UpdateVacancyAsync(vacancy, ct);
                TempData[Alerts.Success] = $"Vacancy '{vacancy.Name}' disimpan.";
                return RedirectToAction(nameof(Vacancies));
            }
            catch (BusinessRuleException ex)
            {
                ModelState.AddModelError(string.Empty, ex.Message);
            }
        }
        await LoadLookupsAsync(vacancy, ct);
        return View("VacancyEdit", vacancy);
    }

    [HttpPost, ValidateAntiForgeryToken, RequireScreen(ScreenAccess.Update, "addJobVacancy")]
    public async Task<IActionResult> SetVacancyStatus(int id, bool active, CancellationToken ct)
    {
        await recruitment.SetVacancyActiveAsync(id, active, ct);
        TempData[Alerts.Success] = active ? "Vacancy dibuka kembali." : "Vacancy ditutup.";
        return RedirectToAction(nameof(Vacancies));
    }

    [HttpPost, ValidateAntiForgeryToken, RequireScreen(ScreenAccess.Delete, "deleteJobVacancy")]
    public async Task<IActionResult> DeleteVacancies(List<int> ids, CancellationToken ct)
    {
        TempData[Alerts.Success] = $"{await recruitment.DeleteVacanciesAsync(ids, ct)} vacancy dihapus.";
        return RedirectToAction(nameof(Vacancies));
    }

    // ================================================================== helpers

    private static async Task<UploadedFile?> ReadAsync(IFormFile? file, CancellationToken ct)
    {
        if (file is null || file.Length == 0) return null;
        if (file.Length > RecruitmentService.MaxResumeBytes) throw new BusinessRuleException("Ukuran resume maksimal 1 MB.");
        using var ms = new MemoryStream();
        await file.CopyToAsync(ms, ct);
        return new UploadedFile(file.FileName, file.ContentType, ms.ToArray());
    }

    private async Task LoadFiltersAsync(int? jobTitleId, int? vacancyId, int? hiringManagerId, CancellationToken ct)
    {
        var vacancies = await recruitment.GetVacanciesAsync(ct: ct);
        ViewBag.JobTitles = new SelectList(await admin.GetActiveJobTitlesAsync(ct), nameof(JobTitle.Id), nameof(JobTitle.Title), jobTitleId);
        ViewBag.VacancyList = new SelectList(vacancies.Select(v => new { v.Id, Name = v.Name + (v.Status ? "" : " (Closed)") }), "Id", "Name", vacancyId);
        ViewBag.HiringManagers = new SelectList(vacancies.Where(v => v.HiringManager != null).Select(v => v.HiringManager!).DistinctBy(e => e.EmpNumber)
            .Select(e => new { e.EmpNumber, Name = e.FirstName + " " + e.LastName }), "EmpNumber", "Name", hiringManagerId);
    }

    private async Task LoadVacanciesAsync(int? selected, CancellationToken ct) =>
        ViewBag.VacancyList = new SelectList((await recruitment.GetVacanciesAsync(ct: ct)).Where(v => v.Status || v.Id == selected)
            .Select(v => new { v.Id, Name = v.Name + (v.Status ? "" : " (Closed)") }), "Id", "Name", selected);

    private async Task LoadLookupsAsync(JobVacancy? v, CancellationToken ct)
    {
        ViewBag.JobTitles = new SelectList(await admin.GetActiveJobTitlesAsync(ct), nameof(JobTitle.Id), nameof(JobTitle.Title), v?.JobTitleId);
        ViewBag.Employees = new SelectList(
            (await employees.GetAllAsync(ct: ct)).Select(e => new { e.EmpNumber, Name = e.FullName }),
            "EmpNumber", "Name", v?.HiringManagerId);
    }
}
