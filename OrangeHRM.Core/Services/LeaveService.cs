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

    /// <summary>Ajukan cuti; membuat 1 baris ohrm_leave per hari (weekend/libur ditandai otomatis).</summary>
    Task<LeaveRequest> ApplyAsync(int empNumber, LeaveApplyModel model, int? userId, CancellationToken ct = default);

    /// <summary>Batalkan cuti. ownerEmpNumber diisi agar ESS hanya bisa membatalkan miliknya.</summary>
    Task<bool> CancelAsync(long requestId, int? ownerEmpNumber, CancellationToken ct = default);

    /// <summary>emp_number pemilik pengajuan cuti, null bila tidak ada.</summary>
    Task<int?> GetRequestOwnerAsync(long requestId, CancellationToken ct = default);

    Task<bool> ApproveAsync(long requestId, CancellationToken ct = default);
    Task<bool> RejectAsync(long requestId, CancellationToken ct = default);
}

public class LeaveService(OrangeHRMContext db) : ILeaveService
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

    public static LeaveRequestSummary Summarize(LeaveRequest r, bool canApprove)
    {
        var working = r.Leaves.Where(l => l.Status is not (LeaveStatusCode.Weekend or LeaveStatusCode.Holiday)).ToList();
        var statuses = working.Select(l => l.Status).Distinct().ToList();
        var status = statuses.Count switch
        {
            0 => "-",
            1 => LeaveStatusCode.Name(statuses[0]),
            _ => string.Join(", ", working.GroupBy(l => l.Status)
                    .Select(g => $"{LeaveStatusCode.Name(g.Key)} ({g.Sum(x => x.LengthDays ?? 0):0.##})"))
        };
        var cancellable = working.Any(l => l.Status is LeaveStatusCode.PendingApproval or LeaveStatusCode.Scheduled);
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
        await db.SaveChangesAsync(ct); // satu SaveChanges = satu transaksi
        return request;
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

        var changed = false;
        foreach (var leave in request.Leaves.Where(l => l.Status is LeaveStatusCode.PendingApproval or LeaveStatusCode.Scheduled))
        {
            leave.Status = LeaveStatusCode.Cancelled;
            changed = true;
        }
        if (!changed) throw new BusinessRuleException("Tidak ada hari cuti yang bisa dibatalkan.");

        await db.SaveChangesAsync(ct);
        return true;
    }

    public async Task<int?> GetRequestOwnerAsync(long requestId, CancellationToken ct = default) =>
        await db.LeaveRequests.Where(r => r.Id == requestId).Select(r => (int?)r.EmpNumber).FirstOrDefaultAsync(ct);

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
        pending.ForEach(l => l.Status = newStatus);

        await db.SaveChangesAsync(ct);
        return true;
    }
}
