using Microsoft.EntityFrameworkCore;
using OrangeHRM.Data;
using OrangeHRM.Entities;

namespace OrangeHRM.Core.Services;

public record LeaveBalance(long LeaveTypeId, string LeaveTypeName, decimal Entitled, decimal Pending, decimal Scheduled,
    decimal Taken, decimal Available, LeavePeriod Period);

public interface ILeaveEntitlementService
{
    Task<List<LeaveEntitlement>> GetEntitlementsAsync(IReadOnlyCollection<int>? empNumbers, long? leaveTypeId, LeavePeriod period, CancellationToken ct = default);
    Task<LeaveEntitlement?> GetAsync(long id, CancellationToken ct = default);
    /// <summary>
    /// Tambah jatah. Bila sudah ada jatah employee+type+periode yang sama, jumlah harinya ditambahkan
    /// ke jatah tsb (perilaku OrangeHRM). id &gt; 0 = ubah jumlah hari.
    /// </summary>
    Task<LeaveEntitlement> SaveAsync(long id, int empNumber, long leaveTypeId, LeavePeriod period, decimal days, string? note, int? userId, CancellationToken ct = default);
    /// <summary>Soft delete; ditolak bila jatah sudah terpakai.</summary>
    Task DeleteAsync(long id, CancellationToken ct = default);
    Task<List<LeaveBalance>> GetBalancesAsync(int empNumber, DateTime date, CancellationToken ct = default);
}

public class LeaveEntitlementService(OrangeHRMContext db, ILeavePeriodService periods, IConfigService config) : ILeaveEntitlementService
{
    public async Task<List<LeaveEntitlement>> GetEntitlementsAsync(IReadOnlyCollection<int>? empNumbers, long? leaveTypeId, LeavePeriod period, CancellationToken ct = default)
    {
        var q = db.LeaveEntitlements.AsNoTracking().Include(x => x.LeaveType).Include(x => x.Employee)
            .Where(x => !x.Deleted && x.FromDate <= period.End && (x.ToDate == null || x.ToDate >= period.Start));
        if (empNumbers is not null) q = q.Where(x => empNumbers.Contains(x.EmpNumber));
        if (leaveTypeId.HasValue) q = q.Where(x => x.LeaveTypeId == leaveTypeId);
        return await q.OrderBy(x => x.Employee!.FirstName).ThenBy(x => x.LeaveType!.Name).ToListAsync(ct);
    }

    public Task<LeaveEntitlement?> GetAsync(long id, CancellationToken ct = default) =>
        db.LeaveEntitlements.AsNoTracking().Include(x => x.LeaveType).Include(x => x.Employee).FirstOrDefaultAsync(x => x.Id == id && !x.Deleted, ct);

    public async Task<LeaveEntitlement> SaveAsync(long id, int empNumber, long leaveTypeId, LeavePeriod period, decimal days, string? note, int? userId, CancellationToken ct = default)
    {
        if (days <= 0 || days > 365) throw new BusinessRuleException("Jumlah hari harus antara 0 dan 365.");
        if (decimal.Round(days, 2) != days) throw new BusinessRuleException("Jumlah hari maksimal 2 angka desimal.");

        LeaveEntitlement row;
        if (id > 0)
        {
            row = await db.LeaveEntitlements.FirstOrDefaultAsync(x => x.Id == id && !x.Deleted, ct)
                  ?? throw new BusinessRuleException("Entitlement tidak ditemukan.");
            if (days < row.DaysUsed) throw new BusinessRuleException($"Jumlah hari tidak boleh kurang dari yang sudah dipakai ({row.DaysUsed:0.##}).");
            row.NoOfDays = days;
        }
        else
        {
            if (!await db.Employees.AnyAsync(e => e.EmpNumber == empNumber && e.PurgedAt == null, ct)) throw new BusinessRuleException("Employee tidak ditemukan.");
            if (!await db.LeaveTypes.AnyAsync(t => t.Id == leaveTypeId && !t.Deleted, ct)) throw new BusinessRuleException("Leave type tidak valid.");

            row = await db.LeaveEntitlements.FirstOrDefaultAsync(x => !x.Deleted && x.EmpNumber == empNumber && x.LeaveTypeId == leaveTypeId
                                                                     && x.FromDate == period.Start && x.ToDate == period.End, ct)
                  ?? db.LeaveEntitlements.Add(new LeaveEntitlement
                  {
                      EmpNumber = empNumber, LeaveTypeId = leaveTypeId, FromDate = period.Start, ToDate = period.End,
                      CreditedDate = DateTime.Today, EntitlementType = 1, CreatedById = userId,
                  }).Entity;
            row.NoOfDays += days;
        }
        if (note is not null) row.Note = string.IsNullOrWhiteSpace(note) ? null : note.Trim()[..Math.Min(note.Trim().Length, 255)];
        await db.SaveChangesAsync(ct);
        return row;
    }

    public async Task DeleteAsync(long id, CancellationToken ct = default)
    {
        var row = await db.LeaveEntitlements.FirstOrDefaultAsync(x => x.Id == id && !x.Deleted, ct)
                  ?? throw new BusinessRuleException("Entitlement tidak ditemukan.");
        if (row.DaysUsed > 0) throw new BusinessRuleException("Entitlement sudah dipakai cuti, tidak bisa dihapus.");
        row.Deleted = true;
        await db.SaveChangesAsync(ct);
    }

    /// <summary>
    /// Saldo per leave type pada periode yang memuat <paramref name="date"/>:
    /// Available = Entitled - Taken - Scheduled - Pending (pending ikut dihitung bila leave.include_pending_leave_in_balance = 1).
    /// </summary>
    public async Task<List<LeaveBalance>> GetBalancesAsync(int empNumber, DateTime date, CancellationToken ct = default)
    {
        var period = await periods.GetPeriodAsync(date, ct);
        var includePending = (await config.GetAsync("leave.include_pending_leave_in_balance", ct)) != "0";
        var types = await db.LeaveTypes.AsNoTracking().Where(t => !t.Deleted).OrderBy(t => t.Name).ToListAsync(ct);

        var entitled = await db.LeaveEntitlements.AsNoTracking()
            .Where(x => x.EmpNumber == empNumber && !x.Deleted && x.FromDate <= period.End && (x.ToDate == null || x.ToDate >= period.Start))
            .GroupBy(x => x.LeaveTypeId).Select(g => new { g.Key, Days = g.Sum(x => x.NoOfDays) })
            .ToDictionaryAsync(x => x.Key, x => x.Days, ct);

        var leaves = await db.Leaves.AsNoTracking()
            .Where(l => l.EmpNumber == empNumber && l.Date >= period.Start && l.Date <= period.End
                        && (l.Status == LeaveStatusCode.PendingApproval || l.Status == LeaveStatusCode.Scheduled || l.Status == LeaveStatusCode.Taken))
            .Select(l => new { l.LeaveTypeId, l.Status, l.Date, Days = l.LengthDays ?? 0 })
            .ToListAsync(ct);

        var today = DateTime.Today;
        return types.Select(t =>
        {
            var mine = leaves.Where(l => l.LeaveTypeId == t.Id).ToList();
            var pending = mine.Where(l => l.Status == LeaveStatusCode.PendingApproval).Sum(l => l.Days);
            var taken = mine.Where(l => l.Status == LeaveStatusCode.Taken || (l.Status == LeaveStatusCode.Scheduled && l.Date < today)).Sum(l => l.Days);
            var scheduled = mine.Where(l => l.Status == LeaveStatusCode.Scheduled && l.Date >= today).Sum(l => l.Days);
            var ent = entitled.GetValueOrDefault(t.Id);
            return new LeaveBalance(t.Id, t.Name, ent, pending, scheduled, taken, ent - taken - scheduled - (includePending ? pending : 0), period);
        }).ToList();
    }
}
