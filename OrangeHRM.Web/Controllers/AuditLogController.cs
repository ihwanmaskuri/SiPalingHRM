using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using OrangeHRM.Core.Security;
using OrangeHRM.Core.Services;

namespace OrangeHRM.Web.Controllers;

/// <summary>Admin → Audit Log: jejak perubahan data (hanya Admin).</summary>
[Authorize(Roles = Roles.Admin)]
public class AuditLogController(IAuditLogService audit) : Controller
{
    public const int PageSize = 50;

    public async Task<IActionResult> Index(AuditSearch search, int page = 1, CancellationToken ct = default)
    {
        ViewBag.Available = await audit.IsAvailableAsync(ct);
        var (items, total) = await audit.SearchAsync(search, page, PageSize, ct);
        ViewBag.Search = search;
        ViewBag.Tables = await audit.GetTablesAsync(ct);
        ViewBag.Page = Math.Max(1, page);
        ViewBag.Pages = (int)Math.Ceiling(total / (double)PageSize);
        ViewBag.Total = total;
        return View(items);
    }
}
