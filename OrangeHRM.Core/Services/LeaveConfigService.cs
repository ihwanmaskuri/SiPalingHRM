using Microsoft.EntityFrameworkCore;
using OrangeHRM.Data;
using OrangeHRM.Entities;

namespace OrangeHRM.Core.Services;

/// <summary>Leave → Configure: Work Week dan Holidays.</summary>
public interface ILeaveConfigService
{
    Task<WorkWeek> GetWorkWeekAsync(CancellationToken ct = default);
    /// <summary>Nilai per hari: 0 = Full Day, 4 = Half Day, 8 = Non-working Day.</summary>
    Task SaveWorkWeekAsync(WorkWeek input, CancellationToken ct = default);

    Task<List<Holiday>> GetHolidaysAsync(DateTime from, DateTime to, CancellationToken ct = default);
    Task<Holiday?> GetHolidayAsync(long id, CancellationToken ct = default);
    /// <summary>Length: 0 = Full Day, 4 = Half Day.</summary>
    Task<Holiday> SaveHolidayAsync(long id, string name, DateTime date, bool recurring, long length, CancellationToken ct = default);
    Task<bool> DeleteHolidayAsync(long id, CancellationToken ct = default);
}

public class LeaveConfigService(OrangeHRMContext db) : ILeaveConfigService
{
    private static readonly byte[] AllowedDayValues = { 0, 4, 8 };

    public async Task<WorkWeek> GetWorkWeekAsync(CancellationToken ct = default) =>
        await db.WorkWeeks.AsNoTracking().OrderBy(w => w.Id).FirstOrDefaultAsync(ct) ?? new WorkWeek { Sat = 8, Sun = 8 };

    public async Task SaveWorkWeekAsync(WorkWeek input, CancellationToken ct = default)
    {
        var values = new[] { input.Mon, input.Tue, input.Wed, input.Thu, input.Fri, input.Sat, input.Sun };
        if (values.Any(v => !AllowedDayValues.Contains(v))) throw new BusinessRuleException("Nilai hari harus Full Day, Half Day, atau Non-working Day.");
        if (values.All(v => v == 8)) throw new BusinessRuleException("Minimal satu hari kerja dalam seminggu.");

        var row = await db.WorkWeeks.OrderBy(w => w.Id).FirstOrDefaultAsync(ct);
        if (row is null) db.WorkWeeks.Add(row = new WorkWeek());
        row.Mon = input.Mon; row.Tue = input.Tue; row.Wed = input.Wed; row.Thu = input.Thu;
        row.Fri = input.Fri; row.Sat = input.Sat; row.Sun = input.Sun;
        await db.SaveChangesAsync(ct);
    }

    /// <summary>Hari libur pada rentang tanggal; libur berulang (recurring) ikut ditampilkan pada tahun-tahun dalam rentang.</summary>
    public async Task<List<Holiday>> GetHolidaysAsync(DateTime from, DateTime to, CancellationToken ct = default)
    {
        var rows = await db.Holidays.AsNoTracking()
            .Where(h => h.Date != null && ((h.Date >= from && h.Date <= to) || h.Recurring == 1))
            .ToListAsync(ct);
        return rows.Where(h => h.Recurring == 1 || (h.Date >= from && h.Date <= to))
                   .OrderBy(h => h.Recurring == 1 ? new DateTime(from.Year, h.Date!.Value.Month, Math.Min(h.Date.Value.Day, 28)) : h.Date)
                   .ToList();
    }

    public Task<Holiday?> GetHolidayAsync(long id, CancellationToken ct = default) =>
        db.Holidays.AsNoTracking().FirstOrDefaultAsync(h => h.Id == id, ct);

    public async Task<Holiday> SaveHolidayAsync(long id, string name, DateTime date, bool recurring, long length, CancellationToken ct = default)
    {
        var n = (name ?? "").Trim();
        if (n.Length is 0 or > 200) throw new BusinessRuleException("Nama hari libur wajib diisi (maks. 200 karakter).");
        if (length is not (0 or 4)) throw new BusinessRuleException("Length harus Full Day atau Half Day.");
        var d = date.Date;
        if (await db.Holidays.AnyAsync(h => h.Id != id && h.Date == d, ct)) throw new BusinessRuleException($"Sudah ada hari libur pada {d:yyyy-MM-dd}.");

        Holiday row;
        if (id == 0) db.Holidays.Add(row = new Holiday());
        else row = await db.Holidays.FirstOrDefaultAsync(h => h.Id == id, ct) ?? throw new BusinessRuleException("Hari libur tidak ditemukan.");
        row.Description = n;
        row.Date = d;
        row.Recurring = (byte)(recurring ? 1 : 0);
        row.Length = length;
        await db.SaveChangesAsync(ct);
        return row;
    }

    public async Task<bool> DeleteHolidayAsync(long id, CancellationToken ct = default)
    {
        var row = await db.Holidays.FirstOrDefaultAsync(h => h.Id == id, ct);
        if (row is null) return false;
        db.Holidays.Remove(row);
        await db.SaveChangesAsync(ct);
        return true;
    }
}
