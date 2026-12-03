using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using OrangeHRM.Core;
using OrangeHRM.Core.Security;
using OrangeHRM.Core.Services;
using OrangeHRM.Entities;
using OrangeHRM.Web.Infrastructure;
using OrangeHRM.Web.Models;

namespace OrangeHRM.Web.Controllers;

public class RecruitmentController(IRecruitmentService recruitment, IAdminService admin, IEmployeeService employees) : Controller
{
    [RequireScreen("viewJobVacancy", "viewCandidates")]
    public async Task<IActionResult> Index(CancellationToken ct) => View(new RecruitmentIndexViewModel
    {
        Vacancies = await recruitment.GetVacanciesAsync(ct: ct),
        Candidates = await recruitment.GetCandidatesAsync(ct),
    });

    [RequireScreen("addJobVacancy")]
    public async Task<IActionResult> Create(CancellationToken ct)
    {
        await LoadLookupsAsync(null, ct);
        return View(new JobVacancy { Status = true, NumberOfPositions = 1 });
    }

    [HttpPost, ValidateAntiForgeryToken, RequireScreen("addJobVacancy")]
    public async Task<IActionResult> Create(JobVacancy vacancy, CancellationToken ct)
    {
        if (vacancy.JobTitleId <= 0) ModelState.AddModelError(nameof(vacancy.JobTitleId), "Job title wajib dipilih.");
        if (ModelState.IsValid)
        {
            try
            {
                await recruitment.CreateVacancyAsync(vacancy, ct);
                TempData[Alerts.Success] = $"Vacancy '{vacancy.Name}' berhasil dibuat.";
                return RedirectToAction(nameof(Index));
            }
            catch (BusinessRuleException ex)
            {
                ModelState.AddModelError(string.Empty, ex.Message);
            }
        }
        await LoadLookupsAsync(vacancy, ct);
        return View(vacancy);
    }

    private async Task LoadLookupsAsync(JobVacancy? v, CancellationToken ct)
    {
        ViewBag.JobTitles = new SelectList(await admin.GetActiveJobTitlesAsync(ct), nameof(JobTitle.Id), nameof(JobTitle.Title), v?.JobTitleId);
        ViewBag.Employees = new SelectList(
            (await employees.GetAllAsync(ct: ct)).Select(e => new { e.EmpNumber, Name = e.FullName }),
            "EmpNumber", "Name", v?.HiringManagerId);
    }
}
