using Microsoft.EntityFrameworkCore;
using OrangeHRM.Data;

namespace OrangeHRM.Core.Services;

public record DirectoryEntry(int EmpNumber, string Name, string? JobTitle, string? Subunit, string? Location,
    string? WorkTelephone, string? Mobile, string? WorkEmail, bool HasPhoto);

public interface IDirectoryService
{
    Task<(List<DirectoryEntry> Items, int Total)> SearchAsync(string? name, int? jobTitleId, int? locationId, int page, int pageSize, CancellationToken ct = default);
    /// <summary>true bila employee aktif (directory hanya menampilkan employee aktif).</summary>
    Task<bool> IsListedAsync(int empNumber, CancellationToken ct = default);
}

/// <summary>Directory: kartu kontak employee aktif, bisa dilihat semua user (screen viewDirectory).</summary>
public class DirectoryService(OrangeHRMContext db) : IDirectoryService
{
    public async Task<(List<DirectoryEntry> Items, int Total)> SearchAsync(string? name, int? jobTitleId, int? locationId, int page, int pageSize, CancellationToken ct = default)
    {
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 100);
        var q = db.Employees.AsNoTracking().Where(e => e.PurgedAt == null && e.TerminationId == null);
        if (!string.IsNullOrWhiteSpace(name))
        {
            var n = name.Trim();
            q = q.Where(e => (e.FirstName + " " + e.LastName).Contains(n) || (e.FirstName + " " + e.MiddleName + " " + e.LastName).Contains(n));
        }
        if (jobTitleId is int jt) q = q.Where(e => e.JobTitleId == jt);
        if (locationId is int loc) q = q.Where(e => db.EmpLocations.Any(l => l.EmpNumber == e.EmpNumber && l.LocationId == loc));

        var total = await q.CountAsync(ct);
        var rows = await q.OrderBy(e => e.FirstName).ThenBy(e => e.LastName).Skip((page - 1) * pageSize).Take(pageSize)
            .Select(e => new
            {
                e.EmpNumber, e.FirstName, e.MiddleName, e.LastName, e.WorkTelephone, e.Mobile, e.WorkEmail,
                JobTitle = e.JobTitle != null ? e.JobTitle.Title : null, Subunit = e.Subunit != null ? e.Subunit.Name : null,
            }).ToListAsync(ct);
        var ids = rows.Select(r => r.EmpNumber).ToList();
        var locations = await (from l in db.EmpLocations.AsNoTracking()
                               join place in db.Locations.AsNoTracking() on l.LocationId equals place.Id
                               where ids.Contains(l.EmpNumber)
                               select new { l.EmpNumber, place.Name }).ToListAsync(ct);
        var photos = (await db.EmpPictures.AsNoTracking().Where(p => ids.Contains(p.EmpNumber)).Select(p => p.EmpNumber).ToListAsync(ct)).ToHashSet();

        return (rows.Select(r => new DirectoryEntry(r.EmpNumber,
            string.Join(" ", new[] { r.FirstName, r.MiddleName, r.LastName }.Where(s => !string.IsNullOrWhiteSpace(s))),
            r.JobTitle, r.Subunit, locations.FirstOrDefault(l => l.EmpNumber == r.EmpNumber)?.Name,
            r.WorkTelephone, r.Mobile, r.WorkEmail, photos.Contains(r.EmpNumber))).ToList(), total);
    }

    public Task<bool> IsListedAsync(int empNumber, CancellationToken ct = default) =>
        db.Employees.AnyAsync(e => e.EmpNumber == empNumber && e.PurgedAt == null && e.TerminationId == null, ct);
}
