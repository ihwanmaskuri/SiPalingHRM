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
    /// <param name="empNumbers">null = semua employee (Admin).</param>
    Task<List<AttendanceSummary>> GetRecordsAsync(IReadOnlyCollection<int>? empNumbers, DateTime from, DateTime to, CancellationToken ct = default);
}

/// <summary>
/// Punch in/out. Waktu disimpan dalam UTC + waktu lokal user + offset + nama timezone (IANA),
/// sama seperti kolom-kolom OrangeHRM PHP.
/// </summary>
public class AttendanceService(OrangeHRMContext db) : IAttendanceService
{
    public Task<AttendanceRecord?> GetLatestRecordAsync(int empNumber, CancellationToken ct = default) =>
        db.AttendanceRecords.AsNoTracking()
            .Where(a => a.EmpNumber == empNumber)
            .OrderByDescending(a => a.PunchInUtcTime)
            .ThenByDescending(a => a.Id)
            .FirstOrDefaultAsync(ct);

    public async Task<AttendanceRecord> PunchInAsync(int empNumber, string? note, CancellationToken ct = default)
    {
        var latest = await GetLatestRecordAsync(empNumber, ct);
        if (latest?.State == AttendanceRecord.StatePunchedIn)
            throw new BusinessRuleException("Anda masih dalam status PUNCHED IN. Lakukan punch out terlebih dahulu.");

        var (utc, local, offset, tz) = Now();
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

    public async Task<AttendanceRecord> PunchOutAsync(int empNumber, string? note, CancellationToken ct = default)
    {
        var record = await db.AttendanceRecords
            .Where(a => a.EmpNumber == empNumber && a.State == AttendanceRecord.StatePunchedIn)
            .OrderByDescending(a => a.PunchInUtcTime)
            .FirstOrDefaultAsync(ct)
            ?? throw new BusinessRuleException("Belum ada punch in yang aktif.");

        var (utc, local, offset, tz) = Now();
        record.PunchOutUtcTime = utc;
        record.PunchOutUserTime = local;
        record.PunchOutTimeOffset = offset;
        record.PunchOutTimezoneName = tz;
        record.PunchOutNote = Trim(note);
        record.State = AttendanceRecord.StatePunchedOut;
        await db.SaveChangesAsync(ct);
        return record;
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

    private static (DateTime utc, DateTime local, string offset, string tz) Now()
    {
        var utc = DateTime.UtcNow;
        var zone = TimeZoneInfo.Local;
        var local = TimeZoneInfo.ConvertTimeFromUtc(utc, zone);
        var offsetHours = zone.GetUtcOffset(utc).TotalHours;
        var tz = zone.Id;
        if (!zone.HasIanaId && TimeZoneInfo.TryConvertWindowsIdToIanaId(zone.Id, out var iana))
            tz = iana;
        return (utc, local, offsetHours.ToString("0.##", CultureInfo.InvariantCulture), tz);
    }
}
