using Microsoft.EntityFrameworkCore;
using OrangeHRM.Data;
using OrangeHRM.Entities;

namespace OrangeHRM.Core.Services;

public record BuzzItem(long ShareId, long PostId, bool IsShare, int EmpNumber, string AuthorName, string? AuthorJobTitle, string? ShareText,
    string? PostText, int PostAuthorEmpNumber, string? PostAuthorName, DateTime? Time, DateTime? PostTime, bool Edited, int Likes, int Comments,
    bool LikedByMe, IReadOnlyList<long> PhotoIds);

public record BuzzCommentItem(long Id, int EmpNumber, string AuthorName, string? Text, DateTime? Time, bool Edited, int Likes, bool LikedByMe);

public interface IBuzzService
{
    /// <param name="sort">recent | likes | comments</param>
    Task<(List<BuzzItem> Items, int Total)> FeedAsync(int? me, string? sort, int page, int pageSize, CancellationToken ct = default);
    Task<BuzzItem?> GetAsync(long shareId, int? me, CancellationToken ct = default);
    Task<BuzzShare> CreatePostAsync(int empNumber, string? text, IReadOnlyList<UploadedFile> photos, CancellationToken ct = default);
    Task<BuzzShare> ShareAsync(long shareId, int empNumber, string? text, CancellationToken ct = default);
    Task UpdateAsync(long shareId, int empNumber, string? text, CancellationToken ct = default);
    /// <summary>Post asli: post + semua share/komentar/like ikut terhapus. Share: hanya share tersebut.</summary>
    Task DeleteAsync(long shareId, int? empNumber, bool isAdmin, CancellationToken ct = default);
    /// <returns>true = sekarang disukai.</returns>
    Task<bool> ToggleLikeAsync(long shareId, int empNumber, CancellationToken ct = default);

    Task<List<BuzzCommentItem>> GetCommentsAsync(long shareId, int? me, CancellationToken ct = default);
    Task<BuzzComment> AddCommentAsync(long shareId, int empNumber, string? text, CancellationToken ct = default);
    Task UpdateCommentAsync(long commentId, int empNumber, string? text, CancellationToken ct = default);
    Task DeleteCommentAsync(long commentId, int? empNumber, bool isAdmin, CancellationToken ct = default);
    Task<bool> ToggleCommentLikeAsync(long commentId, int empNumber, CancellationToken ct = default);
    Task<BuzzPhoto?> GetPhotoAsync(long photoId, CancellationToken ct = default);
}

public class BuzzService(OrangeHRMContext db) : IBuzzService
{
    public const int MaxPhotos = 5, MaxPhotoBytes = 2 * 1024 * 1024, MaxTextLength = 65_530;
    private static readonly string[] PhotoTypes = { ".jpg", ".jpeg", ".png", ".gif", ".webp" };

    // ================================================================== feed

    public async Task<(List<BuzzItem> Items, int Total)> FeedAsync(int? me, string? sort, int page, int pageSize, CancellationToken ct = default)
    {
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 50);
        // hanya item dari employee yang masih aktif (seperti OrangeHRM)
        var q = db.BuzzShares.AsNoTracking().Where(s => db.Employees.Any(e => e.EmpNumber == s.EmpNumber && e.PurgedAt == null && e.TerminationId == null));
        var total = await q.CountAsync(ct);
        q = sort switch
        {
            "likes" => q.OrderByDescending(s => s.NumberOfLikes ?? 0).ThenByDescending(s => s.ShareUtcTime),
            "comments" => q.OrderByDescending(s => s.NumberOfComments ?? 0).ThenByDescending(s => s.ShareUtcTime),
            _ => q.OrderByDescending(s => s.ShareUtcTime).ThenByDescending(s => s.Id),
        };
        var shares = await q.Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(ct);
        return (await MapAsync(shares, me, ct), total);
    }

    public async Task<BuzzItem?> GetAsync(long shareId, int? me, CancellationToken ct = default)
    {
        var s = await db.BuzzShares.AsNoTracking().FirstOrDefaultAsync(x => x.Id == shareId, ct);
        return s is null ? null : (await MapAsync(new List<BuzzShare> { s }, me, ct)).Single();
    }

    private async Task<List<BuzzItem>> MapAsync(List<BuzzShare> shares, int? me, CancellationToken ct)
    {
        var postIds = shares.Select(s => s.PostId).Distinct().ToList();
        var shareIds = shares.Select(s => s.Id).ToList();
        var posts = await db.BuzzPosts.AsNoTracking().Where(p => postIds.Contains(p.Id)).ToDictionaryAsync(p => p.Id, ct);
        var photos = await db.BuzzPhotos.AsNoTracking().Where(p => postIds.Contains(p.PostId)).Select(p => new { p.Id, p.PostId }).ToListAsync(ct);
        var liked = me is int m
            ? (await db.BuzzLikesOnShare.AsNoTracking().Where(l => shareIds.Contains(l.ShareId) && l.EmpNumber == m).Select(l => l.ShareId).ToListAsync(ct)).ToHashSet()
            : new HashSet<long>();
        var empIds = shares.Select(s => s.EmpNumber).Concat(posts.Values.Select(p => p.EmpNumber)).Distinct().ToList();
        var emps = await db.Employees.AsNoTracking().Where(e => empIds.Contains(e.EmpNumber))
            .Select(e => new { e.EmpNumber, Name = e.FirstName + " " + e.LastName, Job = e.JobTitle != null ? e.JobTitle.Title : null })
            .ToDictionaryAsync(e => e.EmpNumber, ct);

        return shares.Select(s =>
        {
            var p = posts.GetValueOrDefault(s.PostId);
            return new BuzzItem(s.Id, s.PostId, s.Type == BuzzShare.TypeShare, s.EmpNumber, emps.GetValueOrDefault(s.EmpNumber)?.Name ?? "(deleted)",
                emps.GetValueOrDefault(s.EmpNumber)?.Job, s.Type == BuzzShare.TypeShare ? s.Text : null, p?.Text, p?.EmpNumber ?? 0,
                p is null ? null : emps.GetValueOrDefault(p.EmpNumber)?.Name, s.ShareTime, p?.PostTime,
                s.Type == BuzzShare.TypeShare ? s.UpdatedAt != null : p?.UpdatedAt != null,
                s.NumberOfLikes ?? 0, s.NumberOfComments ?? 0, liked.Contains(s.Id),
                photos.Where(x => x.PostId == s.PostId).Select(x => x.Id).ToList());
        }).ToList();
    }

    // ================================================================== post / share

    public async Task<BuzzShare> CreatePostAsync(int empNumber, string? text, IReadOnlyList<UploadedFile> photos, CancellationToken ct = default)
    {
        text = string.IsNullOrWhiteSpace(text) ? null : text.Trim();
        if (text is null && photos.Count == 0) throw new BusinessRuleException("Tulis sesuatu atau tambahkan foto.");
        if (text?.Length > MaxTextLength) throw new BusinessRuleException("Teks terlalu panjang.");
        if (photos.Count > MaxPhotos) throw new BusinessRuleException($"Maksimal {MaxPhotos} foto.");
        foreach (var f in photos)
        {
            if (f.Content.Length == 0 || f.Content.Length > MaxPhotoBytes) throw new BusinessRuleException("Ukuran foto maksimal 2 MB.");
            if (!PhotoTypes.Contains(Path.GetExtension(f.FileName).ToLowerInvariant())) throw new BusinessRuleException("Foto harus jpg, png, gif atau webp.");
        }

        var (local, utc) = Now();
        var post = new BuzzPost { EmpNumber = empNumber, Text = text, PostTime = local, PostUtcTime = utc };
        db.BuzzPosts.Add(post);
        await db.SaveChangesAsync(ct);
        foreach (var f in photos)
            db.BuzzPhotos.Add(new BuzzPhoto
            {
                PostId = post.Id, Photo = f.Content, FileName = Trunc(Path.GetFileName(f.FileName), 100), FileType = Trunc(f.ContentType ?? "image/jpeg", 50),
                Size = f.Content.Length.ToString(),
            });
        var share = new BuzzShare { PostId = post.Id, EmpNumber = empNumber, Type = BuzzShare.TypePost, NumberOfLikes = 0, NumberOfComments = 0, ShareTime = local, ShareUtcTime = utc };
        db.BuzzShares.Add(share);
        await db.SaveChangesAsync(ct);
        return share;
    }

    public async Task<BuzzShare> ShareAsync(long shareId, int empNumber, string? text, CancellationToken ct = default)
    {
        var src = await db.BuzzShares.AsNoTracking().FirstOrDefaultAsync(s => s.Id == shareId, ct) ?? throw new BusinessRuleException("Post tidak ditemukan.");
        if (text?.Length > MaxTextLength) throw new BusinessRuleException("Teks terlalu panjang.");
        var (local, utc) = Now();
        var share = new BuzzShare
        {
            PostId = src.PostId, EmpNumber = empNumber, Type = BuzzShare.TypeShare, Text = string.IsNullOrWhiteSpace(text) ? null : text.Trim(),
            NumberOfLikes = 0, NumberOfComments = 0, ShareTime = local, ShareUtcTime = utc,
        };
        db.BuzzShares.Add(share);
        await db.SaveChangesAsync(ct);
        return share;
    }

    public async Task UpdateAsync(long shareId, int empNumber, string? text, CancellationToken ct = default)
    {
        var s = await db.BuzzShares.FirstOrDefaultAsync(x => x.Id == shareId, ct) ?? throw new BusinessRuleException("Post tidak ditemukan.");
        if (s.EmpNumber != empNumber) throw new BusinessRuleException("Hanya pemilik yang bisa mengubah post ini.");
        text = string.IsNullOrWhiteSpace(text) ? null : text.Trim();
        if (text?.Length > MaxTextLength) throw new BusinessRuleException("Teks terlalu panjang.");
        var (local, utc) = Now();
        if (s.Type == BuzzShare.TypePost)
        {
            var p = await db.BuzzPosts.FirstAsync(x => x.Id == s.PostId, ct);
            if (text is null && !await db.BuzzPhotos.AnyAsync(x => x.PostId == p.Id, ct)) throw new BusinessRuleException("Post tidak boleh kosong.");
            p.Text = text;
            p.UpdatedAt = local;
            p.UpdatedUtcTime = utc;
        }
        else
        {
            s.Text = text;
            s.UpdatedAt = local;
            s.UpdatedUtcTime = utc;
        }
        await db.SaveChangesAsync(ct);
    }

    public async Task DeleteAsync(long shareId, int? empNumber, bool isAdmin, CancellationToken ct = default)
    {
        var s = await db.BuzzShares.FirstOrDefaultAsync(x => x.Id == shareId, ct) ?? throw new BusinessRuleException("Post tidak ditemukan.");
        if (!isAdmin && s.EmpNumber != empNumber) throw new BusinessRuleException("Hanya pemilik atau Admin yang bisa menghapus post ini.");

        var shares = s.Type == BuzzShare.TypePost ? await db.BuzzShares.Where(x => x.PostId == s.PostId).ToListAsync(ct) : new List<BuzzShare> { s };
        var sids = shares.Select(x => x.Id).ToList();
        var comments = await db.BuzzComments.Where(c => sids.Contains(c.ShareId)).ToListAsync(ct);
        var cids = comments.Select(c => c.Id).ToList();
        db.BuzzLikesOnComment.RemoveRange(await db.BuzzLikesOnComment.Where(l => cids.Contains(l.CommentId)).ToListAsync(ct));
        db.BuzzComments.RemoveRange(comments);
        db.BuzzLikesOnShare.RemoveRange(await db.BuzzLikesOnShare.Where(l => sids.Contains(l.ShareId)).ToListAsync(ct));
        db.BuzzShares.RemoveRange(shares);
        if (s.Type == BuzzShare.TypePost)
        {
            db.BuzzPhotos.RemoveRange(await db.BuzzPhotos.Where(p => p.PostId == s.PostId).ToListAsync(ct));
            db.BuzzPosts.Remove(await db.BuzzPosts.FirstAsync(p => p.Id == s.PostId, ct));
        }
        await db.SaveChangesAsync(ct);
    }

    public async Task<bool> ToggleLikeAsync(long shareId, int empNumber, CancellationToken ct = default)
    {
        var s = await db.BuzzShares.FirstOrDefaultAsync(x => x.Id == shareId, ct) ?? throw new BusinessRuleException("Post tidak ditemukan.");
        var like = await db.BuzzLikesOnShare.FirstOrDefaultAsync(l => l.ShareId == shareId && l.EmpNumber == empNumber, ct);
        if (like is null)
        {
            var (local, utc) = Now();
            db.BuzzLikesOnShare.Add(new BuzzLikeOnShare { ShareId = shareId, EmpNumber = empNumber, LikeTime = local, LikeUtcTime = utc });
            s.NumberOfLikes = (s.NumberOfLikes ?? 0) + 1;
        }
        else
        {
            db.BuzzLikesOnShare.Remove(like);
            s.NumberOfLikes = Math.Max(0, (s.NumberOfLikes ?? 1) - 1);
        }
        await db.SaveChangesAsync(ct);
        return like is null;
    }

    // ================================================================== comments

    public async Task<List<BuzzCommentItem>> GetCommentsAsync(long shareId, int? me, CancellationToken ct = default)
    {
        var comments = await db.BuzzComments.AsNoTracking().Where(c => c.ShareId == shareId).OrderBy(c => c.CommentUtcTime).ThenBy(c => c.Id).ToListAsync(ct);
        var ids = comments.Select(c => c.Id).ToList();
        var liked = me is int m
            ? (await db.BuzzLikesOnComment.AsNoTracking().Where(l => ids.Contains(l.CommentId) && l.EmpNumber == m).Select(l => l.CommentId).ToListAsync(ct)).ToHashSet()
            : new HashSet<long>();
        var empIds = comments.Select(c => c.EmpNumber).Distinct().ToList();
        var names = await db.Employees.AsNoTracking().Where(e => empIds.Contains(e.EmpNumber)).ToDictionaryAsync(e => e.EmpNumber, e => e.FirstName + " " + e.LastName, ct);
        return comments.Select(c => new BuzzCommentItem(c.Id, c.EmpNumber, names.GetValueOrDefault(c.EmpNumber) ?? "(deleted)", c.Text, c.CommentTime,
            c.UpdatedAt != null, c.NumberOfLikes ?? 0, liked.Contains(c.Id))).ToList();
    }

    public async Task<BuzzComment> AddCommentAsync(long shareId, int empNumber, string? text, CancellationToken ct = default)
    {
        text = (text ?? "").Trim();
        if (text.Length == 0) throw new BusinessRuleException("Komentar tidak boleh kosong.");
        if (text.Length > MaxTextLength) throw new BusinessRuleException("Komentar terlalu panjang.");
        var s = await db.BuzzShares.FirstOrDefaultAsync(x => x.Id == shareId, ct) ?? throw new BusinessRuleException("Post tidak ditemukan.");
        var (local, utc) = Now();
        var c = new BuzzComment { ShareId = shareId, EmpNumber = empNumber, Text = text, NumberOfLikes = 0, CommentTime = local, CommentUtcTime = utc };
        db.BuzzComments.Add(c);
        s.NumberOfComments = (s.NumberOfComments ?? 0) + 1;
        await db.SaveChangesAsync(ct);
        return c;
    }

    public async Task UpdateCommentAsync(long commentId, int empNumber, string? text, CancellationToken ct = default)
    {
        text = (text ?? "").Trim();
        if (text.Length == 0) throw new BusinessRuleException("Komentar tidak boleh kosong.");
        var c = await db.BuzzComments.FirstOrDefaultAsync(x => x.Id == commentId, ct) ?? throw new BusinessRuleException("Komentar tidak ditemukan.");
        if (c.EmpNumber != empNumber) throw new BusinessRuleException("Hanya penulis yang bisa mengubah komentar ini.");
        var (local, utc) = Now();
        c.Text = text;
        c.UpdatedAt = local;
        c.UpdatedUtcTime = utc;
        await db.SaveChangesAsync(ct);
    }

    public async Task DeleteCommentAsync(long commentId, int? empNumber, bool isAdmin, CancellationToken ct = default)
    {
        var c = await db.BuzzComments.FirstOrDefaultAsync(x => x.Id == commentId, ct) ?? throw new BusinessRuleException("Komentar tidak ditemukan.");
        if (!isAdmin && c.EmpNumber != empNumber) throw new BusinessRuleException("Hanya penulis atau Admin yang bisa menghapus komentar ini.");
        db.BuzzLikesOnComment.RemoveRange(await db.BuzzLikesOnComment.Where(l => l.CommentId == commentId).ToListAsync(ct));
        db.BuzzComments.Remove(c);
        var s = await db.BuzzShares.FirstAsync(x => x.Id == c.ShareId, ct);
        s.NumberOfComments = Math.Max(0, (s.NumberOfComments ?? 1) - 1);
        await db.SaveChangesAsync(ct);
    }

    public async Task<bool> ToggleCommentLikeAsync(long commentId, int empNumber, CancellationToken ct = default)
    {
        var c = await db.BuzzComments.FirstOrDefaultAsync(x => x.Id == commentId, ct) ?? throw new BusinessRuleException("Komentar tidak ditemukan.");
        var like = await db.BuzzLikesOnComment.FirstOrDefaultAsync(l => l.CommentId == commentId && l.EmpNumber == empNumber, ct);
        if (like is null)
        {
            var (local, utc) = Now();
            db.BuzzLikesOnComment.Add(new BuzzLikeOnComment { CommentId = commentId, EmpNumber = empNumber, LikeTime = local, LikeUtcTime = utc });
            c.NumberOfLikes = (c.NumberOfLikes ?? 0) + 1;
        }
        else
        {
            db.BuzzLikesOnComment.Remove(like);
            c.NumberOfLikes = Math.Max(0, (c.NumberOfLikes ?? 1) - 1);
        }
        await db.SaveChangesAsync(ct);
        return like is null;
    }

    public Task<BuzzPhoto?> GetPhotoAsync(long photoId, CancellationToken ct = default) =>
        db.BuzzPhotos.AsNoTracking().FirstOrDefaultAsync(p => p.Id == photoId, ct);

    private static (DateTime Local, DateTime Utc) Now()
    {
        var utc = DateTime.UtcNow;
        return (TimeZoneInfo.ConvertTimeFromUtc(utc, TimeZoneInfo.Local), utc);
    }

    private static string Trunc(string s, int max) => s.Length > max ? s[..max] : s;
}
