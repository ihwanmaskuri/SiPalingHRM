using Microsoft.EntityFrameworkCore;
using OrangeHRM.Data;
using OrangeHRM.Entities;

namespace OrangeHRM.Core.Services;

public interface IAdminService
{
    Task<List<JobTitle>> GetActiveJobTitlesAsync(CancellationToken ct = default);
    Task<JobTitle> CreateJobTitleAsync(JobTitle jobTitle, CancellationToken ct = default);
    Task<bool> DeleteJobTitleAsync(int id, CancellationToken ct = default);
    Task<List<Subunit>> GetAllSubunitsAsync(CancellationToken ct = default);
    Task<List<Location>> GetAllLocationsAsync(CancellationToken ct = default);
    Task<List<LeaveType>> GetLeaveTypesAsync(CancellationToken ct = default);
    Task<LeaveType> CreateLeaveTypeAsync(string name, CancellationToken ct = default);
    Task<bool> DeleteLeaveTypeAsync(long id, CancellationToken ct = default);
}

public class AdminService(OrangeHRMContext db) : IAdminService
{
    public Task<List<JobTitle>> GetActiveJobTitlesAsync(CancellationToken ct = default) =>
        db.JobTitles.AsNoTracking()
            .Where(j => j.IsDeleted != true)
            .OrderBy(j => j.Title)
            .ToListAsync(ct);

    public async Task<JobTitle> CreateJobTitleAsync(JobTitle jobTitle, CancellationToken ct = default)
    {
        var title = jobTitle.Title.Trim();
        if (await db.JobTitles.AnyAsync(j => j.Title == title && j.IsDeleted != true, ct))
            throw new BusinessRuleException($"Job title '{title}' sudah ada.");

        jobTitle.Id = 0;
        jobTitle.Title = title;
        jobTitle.IsDeleted = false;
        db.JobTitles.Add(jobTitle);
        await db.SaveChangesAsync(ct);
        return jobTitle;
    }

    /// <summary>Soft delete (is_deleted = 1), sama seperti OrangeHRM.</summary>
    public async Task<bool> DeleteJobTitleAsync(int id, CancellationToken ct = default)
    {
        var jt = await db.JobTitles.FirstOrDefaultAsync(j => j.Id == id, ct);
        if (jt is null) return false;
        jt.IsDeleted = true;
        await db.SaveChangesAsync(ct);
        return true;
    }

    /// <summary>Urut berdasarkan lft (nested set) sehingga hirarki tampil berurutan.</summary>
    public Task<List<Subunit>> GetAllSubunitsAsync(CancellationToken ct = default) =>
        db.Subunits.AsNoTracking().OrderBy(s => s.Lft).ToListAsync(ct);

    public Task<List<Location>> GetAllLocationsAsync(CancellationToken ct = default) =>
        db.Locations.AsNoTracking().OrderBy(l => l.Name).ToListAsync(ct);

    public Task<List<LeaveType>> GetLeaveTypesAsync(CancellationToken ct = default) =>
        db.LeaveTypes.AsNoTracking().Where(t => !t.Deleted).OrderBy(t => t.Name).ToListAsync(ct);

    public async Task<LeaveType> CreateLeaveTypeAsync(string name, CancellationToken ct = default)
    {
        var n = (name ?? string.Empty).Trim();
        if (n.Length is 0 or > 50) throw new BusinessRuleException("Nama leave type wajib diisi (maks. 50 karakter).");
        if (await db.LeaveTypes.AnyAsync(t => t.Name == n && !t.Deleted, ct))
            throw new BusinessRuleException($"Leave type '{n}' sudah ada.");

        var lt = new LeaveType { Name = n };
        db.LeaveTypes.Add(lt);
        await db.SaveChangesAsync(ct);
        return lt;
    }

    /// <summary>Soft delete (deleted = 1).</summary>
    public async Task<bool> DeleteLeaveTypeAsync(long id, CancellationToken ct = default)
    {
        var lt = await db.LeaveTypes.FirstOrDefaultAsync(t => t.Id == id, ct);
        if (lt is null) return false;
        lt.Deleted = true;
        await db.SaveChangesAsync(ct);
        return true;
    }
}
