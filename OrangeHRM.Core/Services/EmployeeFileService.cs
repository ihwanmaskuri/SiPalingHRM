using Microsoft.EntityFrameworkCore;
using OrangeHRM.Data;
using OrangeHRM.Entities;

namespace OrangeHRM.Core.Services;

public record AttachmentInfo(int EmpNumber, int Id, string? FileName, string? Description, int? Size, string? ContentType,
    string? Screen, string? AttachedByName, DateTime? AttachedTime);

public record FileContent(string FileName, string ContentType, byte[] Content);

/// <summary>Lampiran per tab PIM dan foto profil employee.</summary>
public interface IEmployeeFileService
{
    Task<List<AttachmentInfo>> GetAttachmentsAsync(int empNumber, string screen, CancellationToken ct = default);
    Task<FileContent?> GetAttachmentContentAsync(int empNumber, int id, CancellationToken ct = default);
    Task<string?> GetAttachmentScreenAsync(int empNumber, int id, CancellationToken ct = default);
    Task<AttachmentInfo> AddAttachmentAsync(int empNumber, string screen, string fileName, string? contentType, byte[] content,
        string? description, int? attachedByUserId, string? attachedByName, CancellationToken ct = default);
    Task UpdateAttachmentDescriptionAsync(int empNumber, int id, string? description, CancellationToken ct = default);
    Task<bool> DeleteAttachmentAsync(int empNumber, int id, CancellationToken ct = default);

    Task<FileContent?> GetPhotoAsync(int empNumber, CancellationToken ct = default);
    Task<bool> HasPhotoAsync(int empNumber, CancellationToken ct = default);
    Task SetPhotoAsync(int empNumber, string fileName, byte[] content, CancellationToken ct = default);
    Task<bool> DeletePhotoAsync(int empNumber, CancellationToken ct = default);
}

public class EmployeeFileService(OrangeHRMContext db) : IEmployeeFileService
{
    /// <summary>Batas ukuran file (OrangeHRM default 1 MB).</summary>
    public const int MaxAttachmentBytes = 1024 * 1024;
    public const int MaxPhotoBytes = 1024 * 1024;

    public Task<List<AttachmentInfo>> GetAttachmentsAsync(int empNumber, string screen, CancellationToken ct = default) =>
        db.EmpAttachments.AsNoTracking()
            .Where(a => a.EmpNumber == empNumber && a.Screen == screen)
            .OrderByDescending(a => a.AttachedTime)
            .Select(a => new AttachmentInfo(a.EmpNumber, a.AttachId, a.FileName, a.Description, a.Size, a.ContentType,
                a.Screen, a.AttachedByName, a.AttachedTime))
            .ToListAsync(ct);

    public async Task<FileContent?> GetAttachmentContentAsync(int empNumber, int id, CancellationToken ct = default)
    {
        var a = await db.EmpAttachments.AsNoTracking().FirstOrDefaultAsync(x => x.EmpNumber == empNumber && x.AttachId == id, ct);
        return a?.Content is null ? null
            : new FileContent(a.FileName ?? $"attachment-{id}", string.IsNullOrWhiteSpace(a.ContentType) ? "application/octet-stream" : a.ContentType, a.Content);
    }

    public Task<string?> GetAttachmentScreenAsync(int empNumber, int id, CancellationToken ct = default) =>
        db.EmpAttachments.AsNoTracking().Where(x => x.EmpNumber == empNumber && x.AttachId == id).Select(x => x.Screen).FirstOrDefaultAsync(ct);

    public async Task<AttachmentInfo> AddAttachmentAsync(int empNumber, string screen, string fileName, string? contentType, byte[] content,
        string? description, int? attachedByUserId, string? attachedByName, CancellationToken ct = default)
    {
        if (PimSections.Find(screen) is null) throw new BusinessRuleException("Bagian (screen) lampiran tidak valid.");
        if (content.Length == 0) throw new BusinessRuleException("File kosong.");
        if (content.Length > MaxAttachmentBytes) throw new BusinessRuleException($"Ukuran file maksimal {MaxAttachmentBytes / 1024} KB.");
        if (!await db.Employees.AnyAsync(e => e.EmpNumber == empNumber && e.PurgedAt == null, ct)) throw new BusinessRuleException("Employee tidak ditemukan.");

        var name = SafeFileName(fileName);
        var nextId = (await db.EmpAttachments.Where(a => a.EmpNumber == empNumber).Select(a => (int?)a.AttachId).MaxAsync(ct) ?? 0) + 1;
        var row = new EmpAttachment
        {
            EmpNumber = empNumber,
            AttachId = nextId,
            FileName = name,
            Description = Trim(description, 200),
            Size = content.Length,
            Content = content,
            ContentType = Trim(contentType, 200) ?? "application/octet-stream",
            Screen = screen,
            AttachedBy = attachedByUserId,
            AttachedByName = Trim(attachedByName, 200),
            AttachedTime = DateTime.Now,
        };
        db.EmpAttachments.Add(row);
        await db.SaveChangesAsync(ct);
        return new AttachmentInfo(empNumber, nextId, row.FileName, row.Description, row.Size, row.ContentType, screen, row.AttachedByName, row.AttachedTime);
    }

    public async Task UpdateAttachmentDescriptionAsync(int empNumber, int id, string? description, CancellationToken ct = default)
    {
        var a = await db.EmpAttachments.FirstOrDefaultAsync(x => x.EmpNumber == empNumber && x.AttachId == id, ct)
                ?? throw new BusinessRuleException("Lampiran tidak ditemukan.");
        a.Description = Trim(description, 200);
        await db.SaveChangesAsync(ct);
    }

    public async Task<bool> DeleteAttachmentAsync(int empNumber, int id, CancellationToken ct = default)
    {
        var a = await db.EmpAttachments.FirstOrDefaultAsync(x => x.EmpNumber == empNumber && x.AttachId == id, ct);
        if (a is null) return false;
        db.EmpAttachments.Remove(a);
        await db.SaveChangesAsync(ct);
        return true;
    }

    // ---------------- Photo ----------------
    public async Task<FileContent?> GetPhotoAsync(int empNumber, CancellationToken ct = default)
    {
        var p = await db.EmpPictures.AsNoTracking().FirstOrDefaultAsync(x => x.EmpNumber == empNumber, ct);
        return p?.Picture is null ? null : new FileContent(p.FileName ?? "photo", p.ContentType ?? DetectImageType(p.Picture) ?? "image/jpeg", p.Picture);
    }

    public Task<bool> HasPhotoAsync(int empNumber, CancellationToken ct = default) =>
        db.EmpPictures.AnyAsync(x => x.EmpNumber == empNumber && x.Picture != null, ct);

    public async Task SetPhotoAsync(int empNumber, string fileName, byte[] content, CancellationToken ct = default)
    {
        if (content.Length == 0) throw new BusinessRuleException("File kosong.");
        if (content.Length > MaxPhotoBytes) throw new BusinessRuleException($"Ukuran foto maksimal {MaxPhotoBytes / 1024} KB.");
        var type = DetectImageType(content) ?? throw new BusinessRuleException("Format foto harus JPG, PNG, atau GIF.");
        if (!await db.Employees.AnyAsync(e => e.EmpNumber == empNumber && e.PurgedAt == null, ct)) throw new BusinessRuleException("Employee tidak ditemukan.");

        var p = await db.EmpPictures.FirstOrDefaultAsync(x => x.EmpNumber == empNumber, ct);
        if (p is null) db.EmpPictures.Add(p = new EmpPicture { EmpNumber = empNumber });
        var (w, h) = ReadImageSize(content);
        p.Picture = content;
        p.FileName = SafeFileName(fileName);
        p.ContentType = type;
        p.FileSize = content.Length.ToString();
        p.Width = w?.ToString();
        p.Height = h?.ToString();
        await db.SaveChangesAsync(ct);
    }

    public async Task<bool> DeletePhotoAsync(int empNumber, CancellationToken ct = default)
    {
        var p = await db.EmpPictures.FirstOrDefaultAsync(x => x.EmpNumber == empNumber, ct);
        if (p is null) return false;
        db.EmpPictures.Remove(p);
        await db.SaveChangesAsync(ct);
        return true;
    }

    /// <summary>Deteksi tipe gambar dari signature byte (bukan dari nama file / header browser).</summary>
    public static string? DetectImageType(byte[] b)
    {
        if (b.Length >= 3 && b[0] == 0xFF && b[1] == 0xD8 && b[2] == 0xFF) return "image/jpeg";
        if (b.Length >= 8 && b[0] == 0x89 && b[1] == 0x50 && b[2] == 0x4E && b[3] == 0x47) return "image/png";
        if (b.Length >= 6 && b[0] == 0x47 && b[1] == 0x49 && b[2] == 0x46 && b[3] == 0x38) return "image/gif";
        return null;
    }

    /// <summary>Ukuran gambar PNG/GIF dari header; JPEG dicari dari marker SOF.</summary>
    public static (int? width, int? height) ReadImageSize(byte[] b)
    {
        try
        {
            if (b.Length >= 24 && b[0] == 0x89 && b[1] == 0x50)
                return ((b[16] << 24) | (b[17] << 16) | (b[18] << 8) | b[19], (b[20] << 24) | (b[21] << 16) | (b[22] << 8) | b[23]);
            if (b.Length >= 10 && b[0] == 0x47 && b[1] == 0x49)
                return (b[6] | (b[7] << 8), b[8] | (b[9] << 8));
            if (b.Length >= 4 && b[0] == 0xFF && b[1] == 0xD8)
            {
                var i = 2;
                while (i + 9 < b.Length)
                {
                    if (b[i] != 0xFF) { i++; continue; }
                    var marker = b[i + 1];
                    var len = (b[i + 2] << 8) | b[i + 3];
                    if (marker is >= 0xC0 and <= 0xCF && marker is not (0xC4 or 0xC8 or 0xCC))
                        return ((b[i + 7] << 8) | b[i + 8], (b[i + 5] << 8) | b[i + 6]);
                    i += 2 + len;
                }
            }
        }
        catch (IndexOutOfRangeException) { }
        return (null, null);
    }

    private static string SafeFileName(string fileName)
    {
        var name = Path.GetFileName((fileName ?? "").Replace('\\', '/')).Trim();
        foreach (var c in Path.GetInvalidFileNameChars()) name = name.Replace(c, '_');
        if (name.Length == 0) name = "file";
        return name.Length > 100 ? name[^100..] : name;
    }

    private static string? Trim(string? s, int max)
    {
        if (string.IsNullOrWhiteSpace(s)) return null;
        s = s.Trim();
        return s.Length > max ? s[..max] : s;
    }
}
