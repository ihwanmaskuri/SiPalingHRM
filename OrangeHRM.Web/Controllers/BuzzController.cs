using Microsoft.AspNetCore.Mvc;
using OrangeHRM.Core;
using OrangeHRM.Core.Security;
using OrangeHRM.Core.Services;
using OrangeHRM.Web.Infrastructure;

namespace OrangeHRM.Web.Controllers;

/// <summary>Buzz: feed internal (post + foto, share, like, komentar). Edit hanya pemilik; hapus pemilik atau Admin.</summary>
[RequireScreen("viewBuzz")]
public class BuzzController(IBuzzService buzz, UserAccess access) : Controller
{
    public const int PageSize = 10;

    public async Task<IActionResult> Index(string? sort, int page = 1, CancellationToken ct = default)
    {
        var (items, total) = await buzz.FeedAsync(access.EmpNumber, sort, page, PageSize, ct);
        ViewBag.Sort = sort is "likes" or "comments" ? sort : "recent";
        ViewBag.Page = Math.Max(1, page);
        ViewBag.Pages = (int)Math.Ceiling(total / (double)PageSize);
        ViewBag.Me = access.EmpNumber;
        ViewBag.IsAdmin = access.IsAdmin;
        return View(items);
    }

    public async Task<IActionResult> Post(long id, long? editComment, CancellationToken ct)
    {
        var item = await buzz.GetAsync(id, access.EmpNumber, ct);
        if (item is null) return NotFound();
        ViewBag.Comments = await buzz.GetCommentsAsync(id, access.EmpNumber, ct);
        ViewBag.Me = access.EmpNumber;
        ViewBag.IsAdmin = access.IsAdmin;
        ViewBag.EditComment = editComment;
        return View(item);
    }

    [HttpPost, ValidateAntiForgeryToken, RequestSizeLimit(12 * 1024 * 1024)]
    public async Task<IActionResult> Create(string? text, List<IFormFile>? photos, CancellationToken ct)
    {
        var me = Me();
        var files = new List<UploadedFile>();
        foreach (var f in photos ?? new())
        {
            if (f.Length == 0) continue;
            if (f.Length > BuzzService.MaxPhotoBytes) throw new BusinessRuleException("Ukuran foto maksimal 2 MB.");
            using var ms = new MemoryStream();
            await f.CopyToAsync(ms, ct);
            files.Add(new UploadedFile(f.FileName, f.ContentType, ms.ToArray()));
        }
        await buzz.CreatePostAsync(me, text, files, ct);
        TempData[Alerts.Success] = "Post dibagikan.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Share(long id, string? text, CancellationToken ct)
    {
        await buzz.ShareAsync(id, Me(), text, ct);
        TempData[Alerts.Success] = "Post di-share.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(long id, string? text, CancellationToken ct)
    {
        await buzz.UpdateAsync(id, Me(), text, ct);
        TempData[Alerts.Success] = "Post diperbarui.";
        return RedirectToAction(nameof(Post), new { id });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(long id, CancellationToken ct)
    {
        await buzz.DeleteAsync(id, access.EmpNumber, access.IsAdmin, ct);
        TempData[Alerts.Success] = "Post dihapus.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Like(long id, string? returnUrl, CancellationToken ct)
    {
        await buzz.ToggleLikeAsync(id, Me(), ct);
        return Back(returnUrl, id);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Comment(long id, string? text, CancellationToken ct)
    {
        await buzz.AddCommentAsync(id, Me(), text, ct);
        return RedirectToAction(nameof(Post), new { id });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> EditComment(long id, long commentId, string? text, CancellationToken ct)
    {
        await buzz.UpdateCommentAsync(commentId, Me(), text, ct);
        return RedirectToAction(nameof(Post), new { id });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteComment(long id, long commentId, CancellationToken ct)
    {
        await buzz.DeleteCommentAsync(commentId, access.EmpNumber, access.IsAdmin, ct);
        return RedirectToAction(nameof(Post), new { id });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> LikeComment(long id, long commentId, CancellationToken ct)
    {
        await buzz.ToggleCommentLikeAsync(commentId, Me(), ct);
        return RedirectToAction(nameof(Post), new { id });
    }

    [ResponseCache(Duration = 3600, Location = ResponseCacheLocation.Client)]
    public async Task<IActionResult> Photo(long id, CancellationToken ct)
    {
        var p = await buzz.GetPhotoAsync(id, ct);
        if (p?.Photo is null) return NotFound();
        Response.Headers["X-Content-Type-Options"] = "nosniff";
        var type = p.FileType is { } t && t.StartsWith("image/") && !t.Contains("svg") ? t : "application/octet-stream";
        return File(p.Photo, type);
    }

    private int Me() => access.EmpNumber ?? throw new BusinessRuleException("Akun ini tidak terhubung ke employee, tidak bisa berinteraksi di Buzz.");

    private IActionResult Back(string? returnUrl, long id) =>
        !string.IsNullOrEmpty(returnUrl) && Url.IsLocalUrl(returnUrl) ? Redirect(returnUrl) : RedirectToAction(nameof(Post), new { id });
}
