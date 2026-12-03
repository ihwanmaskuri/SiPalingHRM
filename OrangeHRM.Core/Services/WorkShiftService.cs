using Microsoft.EntityFrameworkCore;
using OrangeHRM.Data;
using OrangeHRM.Entities;

namespace OrangeHRM.Core.Services;

public interface IWorkShiftService
{
    Task<List<WorkShift>> GetAllAsync(CancellationToken ct = default);
    Task<WorkShift?> GetAsync(int id, CancellationToken ct = default);
    Task<WorkShift> SaveAsync(WorkShift input, CancellationToken ct = default);
    Task<bool> DeleteAsync(int id, CancellationToken ct = default);
}

public class WorkShiftService(OrangeHRMContext db) : IWorkShiftService
{
    public Task<List<WorkShift>> GetAllAsync(CancellationToken ct = default) =>
        db.WorkShifts.AsNoTracking().OrderBy(w => w.Name).ToListAsync(ct);

    public Task<WorkShift?> GetAsync(int id, CancellationToken ct = default) =>
        db.WorkShifts.AsNoTracking().FirstOrDefaultAsync(w => w.Id == id, ct);

    /// <summary>Jam kerja per hari dihitung dari jam mulai-selesai (shift melewati tengah malam didukung).</summary>
    public static decimal CalculateHours(TimeSpan start, TimeSpan end)
    {
        var span = end - start;
        if (span <= TimeSpan.Zero) span += TimeSpan.FromDays(1);
        return Math.Round((decimal)span.TotalHours, 2);
    }

    public async Task<WorkShift> SaveAsync(WorkShift input, CancellationToken ct = default)
    {
        var name = input.Name.Trim();
        if (name.Length == 0) throw new BusinessRuleException("Nama shift wajib diisi.");
        if (input.StartTime == input.EndTime) throw new BusinessRuleException("Jam mulai dan selesai tidak boleh sama.");
        if (await db.WorkShifts.AnyAsync(w => w.Name == name && w.Id != input.Id, ct))
            throw new BusinessRuleException($"Shift '{name}' sudah ada.");

        WorkShift entity;
        if (input.Id == 0)
        {
            entity = new WorkShift();
            db.WorkShifts.Add(entity);
        }
        else
        {
            entity = await db.WorkShifts.FirstOrDefaultAsync(w => w.Id == input.Id, ct)
                     ?? throw new BusinessRuleException("Shift tidak ditemukan.");
        }
        entity.Name = name;
        entity.StartTime = input.StartTime;
        entity.EndTime = input.EndTime;
        entity.HoursPerDay = CalculateHours(input.StartTime, input.EndTime);
        await db.SaveChangesAsync(ct);
        return entity;
    }

    public async Task<bool> DeleteAsync(int id, CancellationToken ct = default)
    {
        var entity = await db.WorkShifts.FirstOrDefaultAsync(w => w.Id == id, ct);
        if (entity is null) return false;
        db.WorkShifts.Remove(entity);
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException)
        {
            throw new BusinessRuleException("Shift tidak bisa dihapus karena masih di-assign ke employee.");
        }
        return true;
    }
}
