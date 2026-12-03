using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using OrangeHRM.Core;
using OrangeHRM.Core.Security;
using OrangeHRM.Core.Services;
using OrangeHRM.Entities;
using OrangeHRM.Web.Infrastructure;

namespace OrangeHRM.Web.Controllers;

/// <summary>Performance → Configure → KPIs (Admin).</summary>
public class KpiController(IPerformanceService performance, IAdminService admin) : Controller
{
    public class KpiForm
    {
        public long Id { get; set; }
        public int? JobTitleId { get; set; }
        public string? Indicator { get; set; }
        public int MinRating { get; set; } = 1;
        public int MaxRating { get; set; } = 5;
        public bool IsDefault { get; set; }
    }

    [RequireScreen("searchKpi")]
    public async Task<IActionResult> Index(int? jobTitleId, CancellationToken ct)
    {
        ViewBag.JobTitles = new SelectList(await admin.GetActiveJobTitlesAsync(ct), nameof(JobTitle.Id), nameof(JobTitle.Title), jobTitleId);
        ViewBag.JobTitleId = jobTitleId;
        return View(await performance.GetKpisAsync(jobTitleId, ct));
    }

    [RequireScreen("saveKpi")]
    public async Task<IActionResult> Edit(long? id, CancellationToken ct)
    {
        var form = new KpiForm();
        if (id is long kid)
        {
            var k = await performance.GetKpiAsync(kid, ct);
            if (k is null) return NotFound();
            form = new KpiForm { Id = k.Id, JobTitleId = k.JobTitleId, Indicator = k.Indicators, MinRating = k.MinRating ?? 0, MaxRating = k.MaxRating ?? 0, IsDefault = k.DefaultKpi == 1 };
        }
        else if (await performance.GetDefaultKpiAsync(ct) is { } def)
        {
            form.MinRating = def.MinRating ?? form.MinRating;
            form.MaxRating = def.MaxRating ?? form.MaxRating;
        }
        await LoadAsync(form.JobTitleId, ct);
        return View(form);
    }

    [HttpPost, ValidateAntiForgeryToken, RequireScreen(ScreenAccess.Create, "saveKpi")]
    public async Task<IActionResult> Edit(KpiForm form, CancellationToken ct)
    {
        try
        {
            if (form.JobTitleId is not int jt) throw new BusinessRuleException("Job Title wajib dipilih.");
            await performance.SaveKpiAsync(form.Id, jt, form.Indicator ?? "", form.MinRating, form.MaxRating, form.IsDefault, ct);
            TempData[Alerts.Success] = "KPI disimpan.";
            return RedirectToAction(nameof(Index));
        }
        catch (BusinessRuleException ex)
        {
            ModelState.AddModelError(string.Empty, ex.Message);
            await LoadAsync(form.JobTitleId, ct);
            return View(form);
        }
    }

    [HttpPost, ValidateAntiForgeryToken, RequireScreen(ScreenAccess.Delete, "searchKpi")]
    public async Task<IActionResult> Delete(List<long> ids, CancellationToken ct)
    {
        TempData[Alerts.Success] = $"{await performance.DeleteKpisAsync(ids, ct)} KPI dihapus.";
        return RedirectToAction(nameof(Index));
    }

    private async Task LoadAsync(int? selected, CancellationToken ct) =>
        ViewBag.JobTitles = new SelectList(await admin.GetActiveJobTitlesAsync(ct), nameof(JobTitle.Id), nameof(JobTitle.Title), selected);
}
