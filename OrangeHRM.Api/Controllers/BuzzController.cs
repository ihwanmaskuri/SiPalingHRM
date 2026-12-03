using Microsoft.AspNetCore.Mvc;
using OrangeHRM.Core;
using OrangeHRM.Core.Security;
using OrangeHRM.Core.Services;

namespace OrangeHRM.Api.Controllers;

/// <summary>Buzz: feed, post (+ foto), share, like, komentar.</summary>
[ApiController]
[Route("api/buzz")]
[RequireScreen("viewBuzz")]
public class BuzzController(IBuzzService buzz, UserAccess access) : ControllerBase
{
    public record TextRequest(string? Text);

    /// <summary>Feed Buzz (share terbaru/terpopuler) dengan halaman.</summary>
    /// <param name="sort">recent | likes | comments</param>
    /// <param name="page">Nomor halaman (mulai 1).</param>
    /// <param name="pageSize">Jumlah item per halaman (1–50).</param>
    /// <param name="ct">Cancellation token.</param>
    [HttpGet("feed")]
    public async Task<IActionResult> Feed(string? sort, int page = 1, int pageSize = 10, CancellationToken ct = default)
    {
        var (items, total) = await buzz.FeedAsync(access.EmpNumber, sort, page, pageSize, ct);
        return Ok(new { total, page, items });
    }

    [HttpGet("shares/{id:long}")]
    public async Task<ActionResult<BuzzItem>> Get(long id, CancellationToken ct) =>
        await buzz.GetAsync(id, access.EmpNumber, ct) is { } item ? item : NotFound();

    /// <summary>multipart/form-data: text + photos (maks 5, 2 MB/foto).</summary>
    [HttpPost("posts"), RequestSizeLimit(12 * 1024 * 1024)]
    public async Task<ActionResult<BuzzItem>> Create([FromForm] string? text, List<IFormFile>? photos, CancellationToken ct)
    {
        var files = new List<UploadedFile>();
        foreach (var f in photos ?? new())
        {
            if (f.Length > BuzzService.MaxPhotoBytes) throw new BusinessRuleException("Ukuran foto maksimal 2 MB.");
            using var ms = new MemoryStream();
            await f.CopyToAsync(ms, ct);
            files.Add(new UploadedFile(f.FileName, f.ContentType, ms.ToArray()));
        }
        var share = await buzz.CreatePostAsync(Me(), text, files, ct);
        return (await buzz.GetAsync(share.Id, access.EmpNumber, ct))!;
    }

    [HttpPost("shares/{id:long}/share")]
    public async Task<ActionResult<BuzzItem>> Share(long id, TextRequest r, CancellationToken ct) =>
        (await buzz.GetAsync((await buzz.ShareAsync(id, Me(), r.Text, ct)).Id, access.EmpNumber, ct))!;

    [HttpPut("shares/{id:long}")]
    public async Task<IActionResult> Update(long id, TextRequest r, CancellationToken ct)
    {
        await buzz.UpdateAsync(id, Me(), r.Text, ct);
        return NoContent();
    }

    [HttpDelete("shares/{id:long}")]
    public async Task<IActionResult> Delete(long id, CancellationToken ct)
    {
        await buzz.DeleteAsync(id, access.EmpNumber, access.IsAdmin, ct);
        return NoContent();
    }

    [HttpPost("shares/{id:long}/like")]
    public async Task<IActionResult> Like(long id, CancellationToken ct) => Ok(new { liked = await buzz.ToggleLikeAsync(id, Me(), ct) });

    [HttpGet("shares/{id:long}/comments")]
    public Task<List<BuzzCommentItem>> Comments(long id, CancellationToken ct) => buzz.GetCommentsAsync(id, access.EmpNumber, ct);

    [HttpPost("shares/{id:long}/comments")]
    public async Task<IActionResult> AddComment(long id, TextRequest r, CancellationToken ct) =>
        Ok(new { id = (await buzz.AddCommentAsync(id, Me(), r.Text, ct)).Id });

    [HttpPut("comments/{commentId:long}")]
    public async Task<IActionResult> UpdateComment(long commentId, TextRequest r, CancellationToken ct)
    {
        await buzz.UpdateCommentAsync(commentId, Me(), r.Text, ct);
        return NoContent();
    }

    [HttpDelete("comments/{commentId:long}")]
    public async Task<IActionResult> DeleteComment(long commentId, CancellationToken ct)
    {
        await buzz.DeleteCommentAsync(commentId, access.EmpNumber, access.IsAdmin, ct);
        return NoContent();
    }

    [HttpPost("comments/{commentId:long}/like")]
    public async Task<IActionResult> LikeComment(long commentId, CancellationToken ct) => Ok(new { liked = await buzz.ToggleCommentLikeAsync(commentId, Me(), ct) });

    [HttpGet("photos/{id:long}")]
    public async Task<IActionResult> Photo(long id, CancellationToken ct)
    {
        var p = await buzz.GetPhotoAsync(id, ct);
        if (p?.Photo is null) return NotFound();
        var type = p.FileType is { } t && t.StartsWith("image/") && !t.Contains("svg") ? t : "application/octet-stream";
        return File(p.Photo, type);
    }

    private int Me() => access.EmpNumber ?? throw new BusinessRuleException("Akun ini tidak terhubung ke employee.");
}
