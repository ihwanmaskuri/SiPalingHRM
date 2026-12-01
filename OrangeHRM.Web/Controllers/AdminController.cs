using Microsoft.AspNetCore.Mvc;
using OrangeHRM.Core;
using OrangeHRM.Core.Security;
using OrangeHRM.Core.Services;
using OrangeHRM.Entities;
using OrangeHRM.Web.Infrastructure;
using OrangeHRM.Web.Models;

namespace OrangeHRM.Web.Controllers;

public class AdminController(IAdminService admin) : Controller
{
    [RequireScreen("viewAdminModule")]
    public async Task<IActionResult> Index(CancellationToken ct) => View(await BuildAsync(null, ct));

    [HttpPost, ValidateAntiForgeryToken, RequireScreen("saveJobTitle")]
    public async Task<IActionResult> CreateJobTitle([Bind(Prefix = "NewJobTitle")] JobTitle jobTitle, CancellationToken ct)
    {
        if (ModelState.IsValid)
        {
            try
            {
                await admin.CreateJobTitleAsync(jobTitle, ct);
                TempData[Alerts.Success] = $"Job title '{jobTitle.Title}' ditambahkan.";
                return RedirectToAction(nameof(Index));
            }
            catch (BusinessRuleException ex)
            {
                ModelState.AddModelError(string.Empty, ex.Message);
            }
        }
        return View(nameof(Index), await BuildAsync(jobTitle, ct));
    }

    [HttpPost, ValidateAntiForgeryToken, RequireScreen("deleteJobTitle")]
    public async Task<IActionResult> DeleteJobTitle(int id, CancellationToken ct)
    {
        if (!await admin.DeleteJobTitleAsync(id, ct)) return NotFound();
        TempData[Alerts.Success] = "Job title dihapus.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost, ValidateAntiForgeryToken, RequireScreen("defineLeaveType")]
    public async Task<IActionResult> CreateLeaveType(string name, CancellationToken ct)
    {
        var lt = await admin.CreateLeaveTypeAsync(name, ct); // error -> BusinessRuleExceptionFilter
        TempData[Alerts.Success] = $"Leave type '{lt.Name}' ditambahkan.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost, ValidateAntiForgeryToken, RequireScreen("deleteLeaveType")]
    public async Task<IActionResult> DeleteLeaveType(long id, CancellationToken ct)
    {
        if (!await admin.DeleteLeaveTypeAsync(id, ct)) return NotFound();
        TempData[Alerts.Success] = "Leave type dihapus.";
        return RedirectToAction(nameof(Index));
    }

    private async Task<AdminIndexViewModel> BuildAsync(JobTitle? newJobTitle, CancellationToken ct) => new()
    {
        JobTitles = await admin.GetActiveJobTitlesAsync(ct),
        Subunits = await admin.GetAllSubunitsAsync(ct),
        Locations = await admin.GetAllLocationsAsync(ct),
        LeaveTypes = await admin.GetLeaveTypesAsync(ct),
        NewJobTitle = newJobTitle ?? new JobTitle(),
    };
}
