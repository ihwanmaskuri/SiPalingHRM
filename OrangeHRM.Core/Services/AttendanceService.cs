using System.Globalization;
using Microsoft.EntityFrameworkCore;
using OrangeHRM.Core.Models;
using OrangeHRM.Data;
using OrangeHRM.Entities;

namespace OrangeHRM.Core.Services;

public interface IAttendanceService
{
    Task<AttendanceRecord?> GetLatestRecordAsync(int empNumber, CancellationToken ct = default);
    Task<AttendanceRecord> PunchInAsync(int empNumber, string? note, CancellationToken ct = default);
    Task<AttendanceRecord> PunchOutAsync(int empNumber, string? note, CancellationToken ct = default);
    /// <param name="at">Waktu lokal (zona server). null = sekarang.</param>
    Task<AttendanceRecord> PunchInAsync(int empNumber, string? note, DateTime? at, CancellationToken ct = default);
    Task<AttendanceRecord> PunchOutAsync(int empNumber, string? note, DateTime? at, CancellationToken ct = default);
    Task<AttendanceRecord?> GetRecordAsync(long id, CancellationToken ct = default);
    /// <summary>Ubah waktu/catatan. Record PUNCHED IN hanya bisa diubah punch in-nya.</summary>
    Task<AttendanceRecord> UpdateRecordAsync(long id, DateTime punchIn, string? punchInNote, DateTime? punchOut, string? punchOutNote, CancellationToken ct = default);
    Task<int> DeleteRecordsAsync(IReadOnlyCollection<long> ids, CancellationToken ct = default);
    /// <summary>Attendance Total Summary Report: total jam (record PUNCHED OUT) per employee.</summary>
    Task<List<AttendanceTotalRow>> SummaryAsync(AttendanceSummaryFilter filter, IReadOnlyCollection<int>? scope, CancellationToken ct = default);
    /// <param name="empNumbers">null = semua employee (Admin).</param>
    Task<List<AttendanceSummary>> GetRecordsAsync(IReadOnlyCollection<int>? empNumbers, DateTime from, DateTime to, CancellationToken ct = default);
}

/// <summary>
/// Punch in/out. Waktu disimpan dalam UTC + waktu lokal user + offset + nama timezone (IANA),
/// sama seperti kolom-kolom OrangeHRM PHP.
/// </summary>
public class AttendanceSummaryFilter
{
    public int? EmpNumber { get; set; }
    public int? JobTitleId { get; set; }
    public int? SubunitId { get; set; }
    public int? EmploymentStatusId { get; set; }
    public DateTime? From { get; set; }
    public DateTime? To { get; set; }
    public bool IncludePast { get; set; }
}

public record AttendanceTotalRow(int EmpNumber, string EmployeeName, string? JobTitle, string? Subunit, bool Past, decimal TotalHours);

public class AttendanceService(OrangeHRMContext db) : IAttendanceService
{
    public Task<AttendanceRecord?> GetLatestRecordAsync(int empNumber, CancellationToken ct = default) =>
        db.AttendanceRecords.AsNoTracking()
            .Where(a => a.EmpNumber == empNumber)
            .OrderByDescending(a => a.PunchInUtcTime)
            .ThenByDescending(a => a.Id)
            .FirstOrDefaultAsync(ct);

    public Task<AttendanceRecord> PunchInAsync(int empNumber, string? note, CancellationToken ct = default) =>
        PunchInAsync(empNumber, note, null, ct);

    public Task<AttendanceRecord> PunchOutAsync(int empNumber, string? note, CancellationToken ct = default) =>
        PunchOutAsync(empNumber, note, null, ct);

    public async Task<AttendanceRecord> PunchInAsync(int empNumber, string? note, DateTime? at, CancellationToken ct = default)
    {
        var latest = await GetLatestRecordAsync(empNumber, ct);
        if (latest?.State == AttendanceRecord.StatePunchedIn)
            throw new BusinessRuleException("Anda masih dalam status PUNCHED IN. Lakukan punch out terlebih dahulu.");

        var (utc, local, offset, tz) = Stamp(at);
        await EnsureNoOverlapAsync(empNumber, utc, null, null, ct);
        var record = new AttendanceRecord
        {
            EmpNumber = empNumber,
            PunchInUtcTime = utc,
            PunchInUserTime = local,
            PunchInTimeOffset = offset,
            PunchInTimezoneName = tz,
            PunchInNote = Trim(note),
            State = AttendanceRecord.StatePunchedIn,
        };
        db.AttendanceRecords.Add(record);
        await db.SaveChangesAsync(ct);
        return record;
    }

    public async Task<AttendanceRecord> PunchOutAsync(int empNumber, string? note, DateTime? at, CancellationToken ct = default)
    {
        var record = await db.AttendanceRecords
            .Where(a => a.EmpNumber == empNumber && a.State == AttendanceRecord.StatePunchedIn)
            .OrderByDescending(a => a.PunchInUtcTime)
            .FirstOrDefaultAsync(ct)
            ?? throw new BusinessRuleException("Belum ada punch in yang aktif.");

        var (utc, local, offset, tz) = Stamp(at);
        if (record.PunchInUtcTime is DateTime inUtc && utc <= inUtc)
            throw new BusinessRuleException("Waktu punch out harus setelah waktu punch in.");
        await EnsureNoOverlapAsync(empNumber, record.PunchInUtcTime ?? utc, utc, record.Id, ct);

        record.PunchOutUtcTime = utc;
        record.PunchOutUserTime = local;
        record.PunchOutTimeOffset = offset;
        record.PunchOutTimezoneName = tz;
        record.PunchOutNote = Trim(note);
        record.State = AttendanceRecord.StatePunchedOut;
        await db.SaveChangesAsync(ct);
        return record;
    }

    public Task<AttendanceRecord?> GetRecordAsync(long id, CancellationToken ct = default) =>
        db.AttendanceRecords.AsNoTracking().FirstOrDefaultAsync(a => a.Id == id, ct);

    public async Task<AttendanceRecord> UpdateRecordAsync(long id, DateTime punchIn, string? punchInNote, DateTime? punchOut, string? punchOutNote,
        CancellationToken ct = default)
    {
        var r = await db.AttendanceRecords.FirstOrDefaultAsync(a => a.Id == id, ct)
                ?? throw new BusinessRuleException("Record attendance tidak ditemukan.");
        var punchedOut = r.State == AttendanceRecord.StatePunchedOut;
        if (punchedOut && punchOut is null) throw new BusinessRuleException("Waktu punch out wajib diisi.");
        if (!punchedOut && punchOut is not null) throw new BusinessRuleException("Record yang masih PUNCHED IN tidak punya waktu punch out.");

        var inStamp = Stamp(punchIn);
        var outStamp = punchOut is DateTime po ? Stamp(po) : default;
        if (punchedOut && outStamp.utc <= inStamp.utc) throw new BusinessRuleException("Waktu punch out harus setelah waktu punch in.");
        await EnsureNoOverlapAsync((int)r.EmpNumber, inStamp.utc, punchedOut ? outStamp.utc : null, r.Id, ct);

        (r.PunchInUtcTime, r.PunchInUserTime, r.PunchInTimeOffset, r.PunchInTimezoneName) = inStamp;
        r.PunchInNote = Trim(punchInNote);
        if (punchedOut)
        {
            (r.PunchOutUtcTime, r.PunchOutUserTime, r.PunchOutTimeOffset, r.PunchOutTimezoneName) = outStamp;
            r.PunchOutNote = Trim(punchOutNote);
        }
        await db.SaveChangesAsync(ct);
        return r;
    }

    public async Task<int> DeleteRecordsAsync(IReadOnlyCollection<long> ids, CancellationToken ct = default)
    {
        var list = await db.AttendanceRecords.Where(a => ids.Contains(a.Id)).ToListAsync(ct);
        db.AttendanceRecords.RemoveRange(list);
        await db.SaveChangesAsync(ct);
        return list.Count;
    }

    /// <summary>
    /// Record lain milik employee yang sama tidak boleh beririsan dengan [in, out).
    /// Record tanpa punch out dianggap berlangsung sampai sekarang/seterusnya.
    /// </summary>
    private async Task EnsureNoOverlapAsync(int empNumber, DateTime inUtc, DateTime? outUtc, long? excludeId, CancellationToken ct)
    {
        var end = outUtc ?? inUtc.AddTicks(1);
        long emp = empNumber;
        var overlap = await db.AttendanceRecords.AsNoTracking().AnyAsync(a => a.EmpNumber == emp
            && (excludeId == null || a.Id != excludeId)
            && a.PunchInUtcTime < end
            && (a.PunchOutUtcTime == null || a.PunchOutUtcTime > inUtc), ct);
        if (overlap) throw new BusinessRuleException("Waktu beririsan (overlap) dengan record attendance lain.");
    }

    public async Task<List<AttendanceTotalRow>> SummaryAsync(AttendanceSummaryFilter filter, IReadOnlyCollection<int>? scope, CancellationToken ct = default)
    {
        var q = db.Employees.AsNoTracking().Where(e => e.PurgedAt == null);
        if (!filter.IncludePast) q = q.Where(e => e.TerminationId == null);
        if (scope is not null) q = q.Where(e => scope.Contains(e.EmpNumber));
        if (filter.EmpNumber is int en) q = q.Where(e => e.EmpNumber == en);
        if (filter.JobTitleId is int jt) q = q.Where(e => e.JobTitleId == jt);
        if (filter.EmploymentStatusId is int es) q = q.Where(e => e.EmploymentStatusId == es);
        if (filter.SubunitId is int su)
        {
            var tree = await new OrganizationService(db).GetSubunitTreeAsync(ct);
            var ids = new HashSet<int> { su };
            bool added;
            do
            {
                added = false;
                foreach (var n in tree.Where(n => n.ParentId is int p && ids.Contains(p) && !ids.Contains(n.Id)))
                    added |= ids.Add(n.Id);
            } while (added);
            q = q.Where(e => e.SubunitId != null && ids.Contains(e.SubunitId.Value));
        }

        var employees = await q.OrderBy(e => e.FirstName).ThenBy(e => e.LastName)
            .Select(e => new
            {
                e.EmpNumber, Name = e.FirstName + " " + e.LastName, Past = e.TerminationId != null,
                JobTitle = e.JobTitle != null ? e.JobTitle.Title : null, Subunit = e.Subunit != null ? e.Subunit.Name : null,
            }).ToListAsync(ct);
        var empIds = employees.Select(e => (long)e.EmpNumber).ToList();

        var recs = db.AttendanceRecords.AsNoTracking()
            .Where(a => a.State == AttendanceRecord.StatePunchedOut && empIds.Contains(a.EmpNumber));
        if (filter.From is DateTime from) recs = recs.Where(a => a.PunchInUserTime >= from.Date);
        if (filter.To is DateTime to) { var end = to.Date.AddDays(1); recs = recs.Where(a => a.PunchInUserTime < end); }
        var times = await recs.Select(a => new { a.EmpNumber, a.PunchInUtcTime, a.PunchOutUtcTime }).ToListAsync(ct);
        var hours = times.Where(t => t.PunchInUtcTime.HasValue && t.PunchOutUtcTime.HasValue)
            .GroupBy(t => (int)t.EmpNumber)
            .ToDictionary(g => g.Key, g => g.Sum(t => (decimal)(t.PunchOutUtcTime!.Value - t.PunchInUtcTime!.Value).TotalHours));

        return employees.Select(e => new AttendanceTotalRow(e.EmpNumber, e.Name, e.JobTitle, e.Subunit, e.Past,
            Math.Round(hours.GetValueOrDefault(e.EmpNumber), 2))).ToList();
    }

    public async Task<List<AttendanceSummary>> GetRecordsAsync(IReadOnlyCollection<int>? empNumbers, DateTime from, DateTime to, CancellationToken ct = default)
    {
        var start = from.Date;
        var end = to.Date.AddDays(1);
        var q = db.AttendanceRecords.AsNoTracking()
            .Where(a => a.PunchInUserTime >= start && a.PunchInUserTime < end);
        if (empNumbers is not null)
        {
            var ids = empNumbers.Select(e => (long)e).ToList();
            q = q.Where(a => ids.Contains(a.EmpNumber));
        }

        var records = await q.OrderByDescending(a => a.PunchInUtcTime).Take(500).ToListAsync(ct);
        var empIds = records.Select(r => (int)r.EmpNumber).Distinct().ToList();
        var names = await db.Employees.AsNoTracking()
            .Where(e => empIds.Contains(e.EmpNumber))
            .ToDictionaryAsync(e => e.EmpNumber, e => e.FirstName + " " + e.LastName, ct);

        return records.Select(r => ToSummary(r, names.GetValueOrDefault((int)r.EmpNumber))).ToList();
    }

    public static AttendanceSummary ToSummary(AttendanceRecord r, string? employeeName) => new(
        r.Id,
        (int)r.EmpNumber,
        employeeName ?? $"#{r.EmpNumber}",
        r.PunchInUserTime,
        r.PunchInNote,
        r.PunchOutUserTime,
        r.PunchOutNote,
        r.State,
        r.PunchInUtcTime.HasValue && r.PunchOutUtcTime.HasValue
            ? Math.Round((r.PunchOutUtcTime.Value - r.PunchInUtcTime.Value).TotalHours, 2)
            : null);

    private static string? Trim(string? s)
    {
        if (string.IsNullOrWhiteSpace(s)) return null;
        s = s.Trim();
        return s.Length > 255 ? s[..255] : s;
    }

    /// <summary>Waktu lokal (zona server) → UTC + offset + nama timezone. null = sekarang. Tidak boleh di masa depan.</summary>
    private static (DateTime utc, DateTime local, string offset, string tz) Stamp(DateTime? at)
    {
        var zone = TimeZoneInfo.Local;
        DateTime utc, local;
        if (at is DateTime t)
        {
            local = new DateTime(t.Year, t.Month, t.Day, t.Hour, t.Minute, 0, DateTimeKind.Unspecified);
            utc = TimeZoneInfo.ConvertTimeToUtc(local, zone);
            if (utc > DateTime.UtcNow.AddMinutes(1)) throw new BusinessRuleException("Waktu attendance tidak boleh di masa depan.");
        }
        else
        {
            utc = DateTime.UtcNow;
            local = TimeZoneInfo.ConvertTimeFromUtc(utc, zone);
        }
        var offsetHours = zone.GetUtcOffset(utc).TotalHours;
        var tz = zone.Id;
        if (!zone.HasIanaId && TimeZoneInfo.TryConvertWindowsIdToIanaId(zone.Id, out var iana))
            tz = iana;
        return (utc, local, offsetHours.ToString("0.##", CultureInfo.InvariantCulture), tz);
    }
}
