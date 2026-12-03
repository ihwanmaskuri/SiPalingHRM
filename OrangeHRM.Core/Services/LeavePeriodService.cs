using Microsoft.EntityFrameworkCore;
using OrangeHRM.Data;
using OrangeHRM.Entities;

namespace OrangeHRM.Core.Services;

public readonly record struct LeavePeriod(DateTime Start, DateTime End)
{
    public bool Contains(DateTime d) => d.Date >= Start && d.Date <= End;
    public override string ToString() => $"{Start:yyyy-MM-dd} - {End:yyyy-MM-dd}";
}

/// <summary>Periode cuti (Leave → Configure → Leave Period). Default 1 Januari bila belum didefinisikan.</summary>
public interface ILeavePeriodService
{
    Task<(int Month, int Day, bool Defined)> GetStartAsync(CancellationToken ct = default);
    Task<LeavePeriod> GetPeriodAsync(DateTime date, CancellationToken ct = default);
    /// <summary>Daftar periode untuk dropdown: 2 periode lalu s/d 1 periode depan.</summary>
    Task<List<LeavePeriod>> GetPeriodsAsync(CancellationToken ct = default);
    Task DefineAsync(int month, int day, CancellationToken ct = default);
}

public class LeavePeriodService(OrangeHRMContext db) : ILeavePeriodService
{
    public async Task<(int Month, int Day, bool Defined)> GetStartAsync(CancellationToken ct = default)
    {
        var h = await db.LeavePeriodHistories.AsNoTracking().OrderByDescending(x => x.CreatedAt).ThenByDescending(x => x.Id).FirstOrDefaultAsync(ct);
        return h is null ? (1, 1, false) : (h.StartMonth, h.StartDay, true);
    }

    public async Task<LeavePeriod> GetPeriodAsync(DateTime date, CancellationToken ct = default)
    {
        var (m, d, _) = await GetStartAsync(ct);
        return Compute(date, m, d);
    }

    public static LeavePeriod Compute(DateTime date, int month, int day)
    {
        var start = new DateTime(date.Year, month, Math.Min(day, DateTime.DaysInMonth(date.Year, month)));
        if (date.Date < start) start = new DateTime(date.Year - 1, month, Math.Min(day, DateTime.DaysInMonth(date.Year - 1, month)));
        return new LeavePeriod(start, start.AddYears(1).AddDays(-1));
    }

    public async Task<List<LeavePeriod>> GetPeriodsAsync(CancellationToken ct = default)
    {
        var (m, d, _) = await GetStartAsync(ct);
        var current = Compute(DateTime.Today, m, d);
        return Enumerable.Range(-2, 4).Select(i => Compute(current.Start.AddYears(i), m, d)).ToList();
    }

    public async Task DefineAsync(int month, int day, CancellationToken ct = default)
    {
        if (month is < 1 or > 12) throw new BusinessRuleException("Bulan tidak valid.");
        if (day < 1 || day > (month == 2 ? 28 : DateTime.DaysInMonth(2001, month))) throw new BusinessRuleException("Tanggal tidak valid untuk bulan tersebut.");
        db.LeavePeriodHistories.Add(new LeavePeriodHistory { StartMonth = month, StartDay = day, CreatedAt = DateTime.Today });
        await db.SaveChangesAsync(ct);
    }
}
