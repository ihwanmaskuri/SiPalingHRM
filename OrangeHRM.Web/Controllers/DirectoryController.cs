using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using OrangeHRM.Core.Security;
using OrangeHRM.Core.Services;
using OrangeHRM.Entities;

namespace OrangeHRM.Web.Controllers;

/// <summary>Directory: kartu kontak employee aktif.</summary>
[RequireScreen("viewDirectory")]
public class DirectoryController(IDirectoryService directory, IEmployeeFileService files, IAdminService admin) : Controller
{
    public const int PageSize = 24;

    public async Task<IActionResult> Index(string? name, int? jobTitleId, int? locationId, int page = 1, CancellationToken ct = default)
    {
        var (items, total) = await directory.SearchAsync(name, jobTitleId, locationId, page, PageSize, ct);
        ViewBag.Name = name;
        ViewBag.Page = Math.Max(1, page);
        ViewBag.Pages = (int)Math.Ceiling(total / (double)PageSize);
        ViewBag.Total = total;
        ViewBag.JobTitles = new SelectList(await admin.GetActiveJobTitlesAsync(ct), nameof(JobTitle.Id), nameof(JobTitle.Title), jobTitleId);
        ViewBag.Locations = new SelectList(await admin.GetAllLocationsAsync(ct), nameof(Location.Id), nameof(Location.Name), locationId);
        return View(items);
    }

    /// <summary>Foto employee aktif untuk kartu directory.</summary>
    [ResponseCache(Duration = 300, Location = ResponseCacheLocation.Client)]
    public async Task<IActionResult> Photo(int id, CancellationToken ct)
    {
        if (!await directory.IsListedAsync(id, ct)) return NotFound();
        var p = await files.GetPhotoAsync(id, ct);
        if (p is null) return NotFound();
        Response.Headers["X-Content-Type-Options"] = "nosniff";
        return File(p.Content, p.ContentType);
    }
}
