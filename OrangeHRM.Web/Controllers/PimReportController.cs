using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using OrangeHRM.Core.Security;
using OrangeHRM.Core.Services;
using OrangeHRM.Entities;
using OrangeHRM.Web.Infrastructure;

namespace OrangeHRM.Web.Controllers;

/// <summary>PIM → Reports: definisi laporan (ohrm_report PIM_DEFINED), jalankan, ekspor CSV.</summary>
public class PimReportController(IPimReportService reports, IAdminService admin, IOrganizationService org,
    IServiceProvider services, AppFormat fmt) : Controller
{
    [RequireScreen("viewDefinedPredefinedReports")]
    public async Task<IActionResult> Index(CancellationToken ct) => View(await reports.GetReportsAsync(ct));

    [RequireScreen("definePredefinedReport")]
    public async Task<IActionResult> Define(long? id, CancellationToken ct)
    {
        var def = id is long rid
            ? await reports.GetDefinitionAsync(rid, ct) ?? throw new OrangeHRM.Core.BusinessRuleException("Laporan tidak ditemukan.")
            : new PimReportDefinition(0, "", new List<long> { 9, 11, 10, 77, 82 }, new List<int> { 1, 6 }, new PimReportCriteria());
        await LoadLookupsAsync(def.Criteria, ct);
        return View(def);
    }

    [HttpPost, ValidateAntiForgeryToken, RequireScreen("definePredefinedReport")]
    public async Task<IActionResult> Define(long id, string name, long[]? fields, int[]? headers, PimReportCriteria criteria, CancellationToken ct)
    {
        var saved = await reports.SaveDefinitionAsync(new PimReportDefinition(id, name, fields ?? Array.Empty<long>(), headers ?? Array.Empty<int>(), criteria), ct);
        TempData[Alerts.Success] = $"Laporan '{saved.Name}' disimpan.";
        return RedirectToAction(nameof(Run), new { id = saved.Id });
    }

    [RequireScreen("displayPredefinedReport")]
    public async Task<IActionResult> Run(long id, CancellationToken ct)
    {
        var def = await reports.GetDefinitionAsync(id, ct);
        if (def is null) return NotFound();
        ViewBag.ReportId = id;
        return View(await reports.RunAsync(def, fmt.DateFormat, ct));
    }

    [RequireScreen("displayPredefinedReport")]
    public async Task<IActionResult> Export(long id, CancellationToken ct)
    {
        var def = await reports.GetDefinitionAsync(id, ct);
        if (def is null) return NotFound();
        var result = await reports.RunAsync(def, fmt.DateFormat, ct);
        var bytes = CsvExport.Build(result.FlatHeader, result.Rows);
        return File(bytes, "text/csv", $"{Sanitize(result.Title)}_{DateTime.Now:yyyyMMdd}.csv");
    }

    [HttpPost, ValidateAntiForgeryToken, RequireScreen(ScreenAccess.Delete, "viewDefinedPredefinedReports")]
    public async Task<IActionResult> Delete(long id, CancellationToken ct)
    {
        if (!await reports.DeleteAsync(id, ct)) return NotFound();
        TempData[Alerts.Success] = "Laporan dihapus.";
        return RedirectToAction(nameof(Index));
    }

    private static string Sanitize(string s) => string.Concat(s.Select(c => char.IsLetterOrDigit(c) ? c : '_'));

    private async Task LoadLookupsAsync(PimReportCriteria c, CancellationToken ct)
    {
        async Task<SelectList> L<T>(int? selected) where T : class, INamedLookup, new() =>
            new(await services.GetRequiredService<ILookupService<T>>().GetAllAsync(ct), "Id", "Name", selected);

        ViewBag.JobTitles = new SelectList(await admin.GetActiveJobTitlesAsync(ct), nameof(JobTitle.Id), nameof(JobTitle.Title), c.JobTitleId);
        ViewBag.Subunits = new SelectList((await org.GetSubunitTreeAsync(ct)).Select(n => new { n.Id, Name = new string(' ', n.Level * 3) + n.Name }), "Id", "Name", c.SubunitId);
        ViewBag.Locations = new SelectList(await admin.GetAllLocationsAsync(ct), nameof(Location.Id), nameof(Location.Name), c.LocationId);
        ViewBag.Statuses = await L<EmploymentStatus>(c.EmploymentStatusId);
        ViewBag.Educations = await L<Education>(c.EducationId);
        ViewBag.Skills = await L<Skill>(c.SkillId);
        ViewBag.Languages = await L<Language>(c.LanguageId);
        ViewBag.PayGrades = await L<PayGrade>(c.PayGradeId);
    }
}
