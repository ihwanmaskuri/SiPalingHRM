using Microsoft.EntityFrameworkCore;
using OrangeHRM.Core.Models;
using OrangeHRM.Data;
using OrangeHRM.Entities;

namespace OrangeHRM.Core.Services;

public interface ILeaveService
{
    Task<List<LeaveType>> GetActiveLeaveTypesAsync(CancellationToken ct = default);

    /// <summary>Daftar pengajuan cuti. empNumbers null = semua employee (Admin).</summary>
    /// <param name="canApprove">Menentukan apakah user boleh approve/reject cuti milik emp_number tertentu.</param>
    Task<List<LeaveRequestSummary>> GetRequestsAsync(IReadOnlyCollection<int>? empNumbers, Func<int, bool> canApprove, CancellationToken ct = default);

    /// <summary>Detail satu pengajuan: hari-hari cuti beserta komentarnya.</summary>
    Task<LeaveRequestDetail?> GetRequestDetailAsync(long requestId, CancellationToken ct = default);

    /// <summary>
    /// Ajukan cuti: 1 baris ohrm_leave per hari (weekend/libur ditandai otomatis), lalu hari kerja
    /// dialokasikan ke jatah cuti (FIFO). Ditolak bila saldo tidak cukup.
    /// </summary>
    Task<LeaveRequest> ApplyAsync(int empNumber, LeaveApplyModel model, int? userId, CancellationToken ct = default);

    /// <summary>Batalkan seluruh pengajuan. ownerEmpNumber diisi agar ESS hanya bisa membatalkan miliknya.</summary>
    Task<bool> CancelAsync(long requestId, int? ownerEmpNumber, CancellationToken ct = default);

    /// <summary>emp_number pemilik pengajuan cuti, null bila tidak ada.</summary>
    Task<int?> GetRequestOwnerAsync(long requestId, CancellationToken ct = default);
    /// <summary>emp_number pemilik satu hari cuti (ohrm_leave.id).</summary>
    Task<int?> GetLeaveOwnerAsync(int leaveId, CancellationToken ct = default);

    Task<bool> ApproveAsync(long requestId, CancellationToken ct = default);
    Task<bool> RejectAsync(long requestId, CancellationToken ct = default);

    /// <summary>Aksi per hari: approve | reject | cancel.</summary>
    Task ChangeLeaveDayAsync(int leaveId, string action, CancellationToken ct = default);

    Task AddLeaveCommentAsync(int leaveId, string comment, int? userId, int? empNumber, CancellationToken ct = default);
    Task AddRequestCommentAsync(long requestId, string comment, int? userId, int? empNumber, CancellationToken ct = default);
}

public class LeaveService(OrangeHRMContext db, INotificationService? notify = null) : ILeaveService
{
    private const decimal HoursPerDay = 8m;

    public Task<List<LeaveType>> GetActiveLeaveTypesAsync(CancellationToken ct = default) =>
        db.LeaveTypes.AsNoTracking().Where(t => !t.Deleted).OrderBy(t => t.Name).ToListAsync(ct);

    public async Task<List<LeaveRequestSummary>> GetRequestsAsync(IReadOnlyCollection<int>? empNumbers, Func<int, bool> canApprove, CancellationToken ct = default)
    {
        var q = db.LeaveRequests.AsNoTracking()
            .Include(r => r.LeaveType)
            .Include(r => r.Employee)
            .Include(r => r.Leaves)
            .Include(r => r.Comments)
            .AsQueryable();
        if (db.Database.IsRelational()) q = q.AsSplitQuery();

        if (empNumbers is not null)
            q = q.Where(r => empNumbers.Contains(r.EmpNumber));

        var list = await q.OrderByDescending(r => r.DateApplied).ThenByDescending(r => r.Id).Take(500).ToListAsync(ct);
        return list.Select(r => Summarize(r, canApprove(r.EmpNumber))).ToList();
    }

    /// <summary>Status tampilan: hari Scheduled yang tanggalnya sudah lewat ditampilkan sebagai Taken.</summary>
    public static short? EffectiveStatus(Leave l) =>
        l.Status == LeaveStatusCode.Scheduled && l.Date < DateTime.Today ? LeaveStatusCode.Taken : l.Status;

    public static LeaveRequestSummary Summarize(LeaveRequest r, bool canApprove)
    {
        var working = r.Leaves.Where(l => l.Status is not (LeaveStatusCode.Weekend or LeaveStatusCode.Holiday)).ToList();
        var statuses = working.Select(EffectiveStatus).Distinct().ToList();
        var status = statuses.Count switch
        {
            0 => "-",
            1 => LeaveStatusCode.Name(statuses[0]),
            _ => string.Join(", ", working.GroupBy(EffectiveStatus)
                    .Select(g => $"{LeaveStatusCode.Name(g.Key)} ({g.Sum(x => x.LengthDays ?? 0):0.##})"))
        };
        var cancellable = working.Any(l => l.Status == LeaveStatusCode.PendingApproval
                                           || (l.Status == LeaveStatusCode.Scheduled && l.Date >= DateTime.Today));
        var pending = working.Any(l => l.Status == LeaveStatusCode.PendingApproval);

        return new LeaveRequestSummary(
            r.Id,
            r.EmpNumber,
            r.Employee?.FullName ?? $"#{r.EmpNumber}",
            r.LeaveType?.Name ?? "-",
            r.DateApplied,
            r.Leaves.Min(l => l.Date),
            r.Leaves.Max(l => l.Date),
            working.Where(l => l.Status != LeaveStatusCode.Cancelled && l.Status != LeaveStatusCode.Rejected)
                   .Sum(l => l.LengthDays ?? 0),
            status,
            cancellable,
            canApprove && pending,
            r.Comments.OrderByDescending(c => c.Created).FirstOrDefault()?.Comments);
    }

    public async Task<LeaveRequestDetail?> GetRequestDetailAsync(long requestId, CancellationToken ct = default)
    {
        var r = await db.LeaveRequests.AsNoTracking()
            .Include(x => x.LeaveType).Include(x => x.Employee).Include(x => x.Leaves).Include(x => x.Comments)
            .FirstOrDefaultAsync(x => x.Id == requestId, ct);
        if (r is null) return null;

        var leaveIds = r.Leaves.Select(l => l.Id).ToList();
        var comments = await db.LeaveComments.AsNoTracking().Where(c => leaveIds.Contains(c.LeaveId)).ToListAsync(ct);
        var days = r.Leaves.OrderBy(l => l.Date).Select(l => new LeaveDayInfo(
            l.Id, l.Date, l.LengthDays ?? 0, l.Status, LeaveStatusCode.Name(EffectiveStatus(l)),
            comments.Where(c => c.LeaveId == l.Id).OrderBy(c => c.Created).Select(c => c.Comments ?? "").ToList())).ToList();

        return new LeaveRequestDetail(Summarize(r, canApprove: false), days,
            r.Comments.OrderBy(c => c.Created).Select(c => c.Comments ?? "").ToList());
    }

    public async Task<LeaveRequest> ApplyAsync(int empNumber, LeaveApplyModel model, int? userId, CancellationToken ct = default)
    {
        if (model.LeaveTypeId is null || model.FromDate is null || model.ToDate is null)
            throw new BusinessRuleException("Leave type dan tanggal wajib diisi.");

        var from = model.FromDate.Value.Date;
        var to = model.ToDate.Value.Date;
        if (to < from) throw new BusinessRuleException("To Date harus sama atau setelah From Date.");

        if (!await db.Employees.AnyAsync(e => e.EmpNumber == empNumber && e.PurgedAt == null, ct))
            throw new BusinessRuleException("Employee tidak ditemukan.");
        if (!await db.LeaveTypes.AnyAsync(t => t.Id == model.LeaveTypeId && !t.Deleted, ct))
            throw new BusinessRuleException("Leave type tidak valid.");

        // Tolak bila bertabrakan dengan cuti yang masih aktif (pending/scheduled/taken).
        var overlap = await db.Leaves.AnyAsync(l => l.EmpNumber == empNumber
                && l.Date >= from && l.Date <= to
                && (l.Status == LeaveStatusCode.PendingApproval || l.Status == LeaveStatusCode.Scheduled || l.Status == LeaveStatusCode.Taken),
            ct);
        if (overlap) throw new BusinessRuleException("Sudah ada cuti lain pada rentang tanggal tersebut.");

        var workWeek = await db.WorkWeeks.AsNoTracking().OrderBy(w => w.Id).FirstOrDefaultAsync(ct)
                       ?? new WorkWeek { Sat = 8, Sun = 8 };
        var holidays = await db.Holidays.AsNoTracking()
            .Where(h => h.Date != null && ((h.Date >= from && h.Date <= to) || h.Recurring == 1))
            .ToListAsync(ct);

        var request = new LeaveRequest
        {
            EmpNumber = empNumber,
            LeaveTypeId = model.LeaveTypeId.Value,
            DateApplied = DateTime.Today,
        };
        request.Leaves.AddRange(BuildLeaveDays(empNumber, model.LeaveTypeId.Value, from, to, workWeek, holidays));

        if (request.Leaves.All(l => l.Status is LeaveStatusCode.Weekend or LeaveStatusCode.Holiday))
            throw new BusinessRuleException("Rentang tanggal yang dipilih tidak mengandung hari kerja.");

        // Alokasi ke jatah cuti (FIFO berdasarkan from_date)
        var entitlements = await db.LeaveEntitlements
            .Where(x => x.EmpNumber == empNumber && x.LeaveTypeId == model.LeaveTypeId && !x.Deleted
                        && x.FromDate <= to && (x.ToDate == null || x.ToDate >= from))
            .OrderBy(x => x.FromDate).ThenBy(x => x.Id)
            .ToListAsync(ct);
        var allocations = Allocate(request.Leaves.Where(l => l.Status == LeaveStatusCode.PendingApproval), entitlements);
        db.LeaveLeaveEntitlements.AddRange(allocations);

        if (!string.IsNullOrWhiteSpace(model.Comment))
        {
            request.Comments.Add(new LeaveRequestComment
            {
                Comments = model.Comment.Trim(),
                Created = DateTime.Now,
                CreatedById = userId,
                CreatedByEmpNumber = empNumber,
            });
        }

        db.LeaveRequests.Add(request);
        await db.SaveChangesAsync(ct); // satu SaveChanges = satu transaksi (request, hari cuti, alokasi, days_used)
        if (notify is not null) await notify.LeaveAsync("apply", request.Id, ct: ct);
        return request;
    }

    /// <summary>
    /// Bagi tiap hari cuti ke jatah yang mencakup tanggalnya, FIFO. Mengubah days_used jatah dan
    /// mengembalikan baris ohrm_leave_leave_entitlement. Saldo kurang -> BusinessRuleException.
    /// </summary>
    public static List<LeaveLeaveEntitlement> Allocate(IEnumerable<Leave> days, IReadOnlyList<LeaveEntitlement> entitlements)
    {
        // Tahap 1: simulasi dengan sisa jatah lokal, agar entitlement tidak berubah bila saldo kurang.
        var remaining = entitlements.ToDictionary(e => e, e => e.NoOfDays - e.DaysUsed);
        var plan = new List<(Leave Day, LeaveEntitlement Ent, decimal Take)>();
        foreach (var day in days)
        {
            var need = day.LengthDays ?? 0;
            var covering = entitlements.Where(e => e.FromDate.Date <= day.Date && (e.ToDate == null || e.ToDate.Value.Date >= day.Date)).ToList();
            foreach (var e in covering)
            {
                if (need <= 0) break;
                var take = Math.Min(need, remaining[e]);
                if (take <= 0) continue;
                remaining[e] -= take;
                need -= take;
                plan.Add((day, e, take));
            }
            if (need > 0)
                throw new BusinessRuleException(
                    $"Saldo cuti tidak mencukupi untuk tanggal {day.Date:yyyy-MM-dd} (sisa {covering.Sum(e => remaining[e]):0.##} hari). Hubungi Admin untuk menambah entitlement.");
        }

        // Tahap 2: terapkan.
        foreach (var (_, e, take) in plan) e.DaysUsed += take;
        return plan.Select(x => new LeaveLeaveEntitlement { Leave = x.Day, Entitlement = x.Ent, EntitlementId = x.Ent.Id, LengthDays = x.Take }).ToList();
    }

    /// <summary>Pecah rentang tanggal menjadi baris ohrm_leave per hari.</summary>
    public static IEnumerable<Leave> BuildLeaveDays(int empNumber, long leaveTypeId, DateTime from, DateTime to,
        WorkWeek workWeek, IReadOnlyCollection<Holiday> holidays)
    {
        for (var d = from.Date; d <= to.Date; d = d.AddDays(1))
        {
            var holiday = holidays.FirstOrDefault(h => h.Date is { } hd &&
                (hd.Date == d || (h.Recurring == 1 && hd.Month == d.Month && hd.Day == d.Day)));
            var dayLength = workWeek.ForDay(d.DayOfWeek); // 0 full, 4 half, 8 off

            short status;
            decimal days;
            if (dayLength >= 8)
            {
                status = LeaveStatusCode.Weekend; days = 0;
            }
            else if (holiday is not null && (holiday.Length ?? 0) == 0)
            {
                status = LeaveStatusCode.Holiday; days = 0;
            }
            else
            {
                status = LeaveStatusCode.PendingApproval;
                days = (dayLength == 4 || holiday is not null) ? 0.5m : 1m;
            }

            yield return new Leave
            {
                Date = d,
                EmpNumber = empNumber,
                LeaveTypeId = leaveTypeId,
                Status = status,
                LengthDays = days,
                LengthHours = days * HoursPerDay,
                DurationType = 0,
            };
        }
    }

    public async Task<bool> CancelAsync(long requestId, int? ownerEmpNumber, CancellationToken ct = default)
    {
        var request = await db.LeaveRequests.Include(r => r.Leaves).FirstOrDefaultAsync(r => r.Id == requestId, ct);
        if (request is null) return false;
        if (ownerEmpNumber.HasValue && request.EmpNumber != ownerEmpNumber.Value)
            throw new BusinessRuleException("Anda tidak berhak membatalkan cuti ini.");

        var targets = request.Leaves.Where(CanCancel).ToList();
        if (targets.Count == 0) throw new BusinessRuleException("Tidak ada hari cuti yang bisa dibatalkan.");
        await SetStatusAsync(targets, LeaveStatusCode.Cancelled, ct);
        if (notify is not null) await notify.LeaveAsync("cancel", requestId, targets.Select(l => l.Id).ToList(), ct);
        return true;
    }

    public async Task<int?> GetRequestOwnerAsync(long requestId, CancellationToken ct = default) =>
        await db.LeaveRequests.Where(r => r.Id == requestId).Select(r => (int?)r.EmpNumber).FirstOrDefaultAsync(ct);

    public async Task<int?> GetLeaveOwnerAsync(int leaveId, CancellationToken ct = default) =>
        await db.Leaves.Where(l => l.Id == leaveId).Select(l => (int?)l.EmpNumber).FirstOrDefaultAsync(ct);

    public Task<bool> ApproveAsync(long requestId, CancellationToken ct = default) =>
        ChangePendingAsync(requestId, LeaveStatusCode.Scheduled, ct);

    public Task<bool> RejectAsync(long requestId, CancellationToken ct = default) =>
        ChangePendingAsync(requestId, LeaveStatusCode.Rejected, ct);

    private async Task<bool> ChangePendingAsync(long requestId, short newStatus, CancellationToken ct)
    {
        var request = await db.LeaveRequests.Include(r => r.Leaves).FirstOrDefaultAsync(r => r.Id == requestId, ct);
        if (request is null) return false;

        var pending = request.Leaves.Where(l => l.Status == LeaveStatusCode.PendingApproval).ToList();
        if (pending.Count == 0) throw new BusinessRuleException("Tidak ada hari cuti yang menunggu persetujuan.");
        await SetStatusAsync(pending, newStatus, ct);
        if (notify is not null)
            await notify.LeaveAsync(newStatus == LeaveStatusCode.Scheduled ? "approve" : "reject", requestId, pending.Select(l => l.Id).ToList(), ct);
        return true;
    }

    public async Task ChangeLeaveDayAsync(int leaveId, string action, CancellationToken ct = default)
    {
        var leave = await db.Leaves.FirstOrDefaultAsync(l => l.Id == leaveId, ct) ?? throw new BusinessRuleException("Hari cuti tidak ditemukan.");
        switch (action.ToLowerInvariant())
        {
            case "approve" when leave.Status == LeaveStatusCode.PendingApproval:
                await SetStatusAsync(new[] { leave }, LeaveStatusCode.Scheduled, ct); break;
            case "reject" when leave.Status == LeaveStatusCode.PendingApproval:
                await SetStatusAsync(new[] { leave }, LeaveStatusCode.Rejected, ct); break;
            case "cancel" when CanCancel(leave):
                await SetStatusAsync(new[] { leave }, LeaveStatusCode.Cancelled, ct); break;
            default:
                throw new BusinessRuleException($"Aksi '{action}' tidak bisa dilakukan pada status {LeaveStatusCode.Name(EffectiveStatus(leave))}.");
        }
        if (notify is not null) await notify.LeaveAsync(action.ToLowerInvariant(), leave.LeaveRequestId, new[] { leave.Id }, ct);
    }

    public async Task AddLeaveCommentAsync(int leaveId, string comment, int? userId, int? empNumber, CancellationToken ct = default)
    {
        var text = Clean(comment) ?? throw new BusinessRuleException("Komentar kosong.");
        if (!await db.Leaves.AnyAsync(l => l.Id == leaveId, ct)) throw new BusinessRuleException("Hari cuti tidak ditemukan.");
        db.LeaveComments.Add(new LeaveComment { LeaveId = leaveId, Comments = text, Created = DateTime.Now, CreatedById = userId, CreatedByEmpNumber = empNumber });
        await db.SaveChangesAsync(ct);
    }

    public async Task AddRequestCommentAsync(long requestId, string comment, int? userId, int? empNumber, CancellationToken ct = default)
    {
        var text = Clean(comment) ?? throw new BusinessRuleException("Komentar kosong.");
        if (!await db.LeaveRequests.AnyAsync(r => r.Id == requestId, ct)) throw new BusinessRuleException("Pengajuan cuti tidak ditemukan.");
        db.LeaveRequestComments.Add(new LeaveRequestComment { LeaveRequestId = requestId, Comments = text, Created = DateTime.Now, CreatedById = userId, CreatedByEmpNumber = empNumber });
        await db.SaveChangesAsync(ct);
    }

    private static bool CanCancel(Leave l) =>
        l.Status == LeaveStatusCode.PendingApproval || (l.Status == LeaveStatusCode.Scheduled && l.Date >= DateTime.Today);

    /// <summary>Ubah status; bila cuti batal/ditolak, jatah yang dipakai dikembalikan (days_used dikurangi).</summary>
    private async Task SetStatusAsync(IReadOnlyCollection<Leave> leaves, short status, CancellationToken ct)
    {
        foreach (var l in leaves) l.Status = status;
        if (status is LeaveStatusCode.Cancelled or LeaveStatusCode.Rejected)
        {
            var ids = leaves.Select(l => l.Id).ToList();
            var links = await db.LeaveLeaveEntitlements.Include(x => x.Entitlement).Where(x => ids.Contains(x.LeaveId)).ToListAsync(ct);
            foreach (var link in links)
            {
                if (link.Entitlement is not null)
                    link.Entitlement.DaysUsed = Math.Max(0, link.Entitlement.DaysUsed - (link.LengthDays ?? 0));
            }
            db.LeaveLeaveEntitlements.RemoveRange(links);
        }
        await db.SaveChangesAsync(ct);
    }

    private static string? Clean(string? s) => string.IsNullOrWhiteSpace(s) ? null : (s.Trim().Length > 255 ? s.Trim()[..255] : s.Trim());
}
