using Microsoft.EntityFrameworkCore;
using OrangeHRM.Data;
using OrangeHRM.Entities;

namespace OrangeHRM.Core.Services;

public interface IEmployeeService
{
    /// <param name="onlyEmpNumbers">null = semua employee; selain itu hanya employee dalam daftar (scope Supervisor).</param>
    Task<List<Employee>> GetAllAsync(string? search = null, bool includePast = false, CancellationToken ct = default,
        IReadOnlyCollection<int>? onlyEmpNumbers = null);
    Task<Employee?> GetByIdAsync(int empNumber, CancellationToken ct = default);
    Task<Employee> CreateAsync(Employee employee, CancellationToken ct = default);
    /// <summary>Simpan tab Personal Details (Contact &amp; Job disimpan lewat IEmployeeProfileService).</summary>
    /// <param name="canChangeEmployeeId">false = Employee Id tidak diubah (mis. ESS edit data sendiri).</param>
    Task<bool> UpdateAsync(Employee employee, CancellationToken ct = default, bool canChangeEmployeeId = true);
    Task<bool> DeleteAsync(int empNumber, CancellationToken ct = default);
}

public class EmployeeService(OrangeHRMContext db) : IEmployeeService
{
    public async Task<List<Employee>> GetAllAsync(string? search = null, bool includePast = false, CancellationToken ct = default,
        IReadOnlyCollection<int>? onlyEmpNumbers = null)
    {
        var q = db.Employees.AsNoTracking()
            .Include(e => e.JobTitle)
            .Include(e => e.Subunit)
            .Where(e => e.PurgedAt == null);

        if (!includePast)
            q = q.Where(e => e.TerminationId == null);

        if (onlyEmpNumbers is not null)
            q = q.Where(e => onlyEmpNumbers.Contains(e.EmpNumber));

        if (!string.IsNullOrWhiteSpace(search))
        {
            var s = search.Trim();
            q = q.Where(e => e.FirstName.Contains(s) || e.LastName.Contains(s) || e.MiddleName.Contains(s)
                             || (e.EmployeeId != null && e.EmployeeId.Contains(s)));
        }

        return await q.OrderBy(e => e.FirstName).ThenBy(e => e.LastName).ToListAsync(ct);
    }

    public Task<Employee?> GetByIdAsync(int empNumber, CancellationToken ct = default) =>
        db.Employees.AsNoTracking()
            .Include(e => e.JobTitle)
            .Include(e => e.Subunit)
            .Include(e => e.Nationality)
            .FirstOrDefaultAsync(e => e.EmpNumber == empNumber && e.PurgedAt == null, ct);

    public async Task<Employee> CreateAsync(Employee employee, CancellationToken ct = default)
    {
        employee.EmpNumber = 0; // identity
        employee.MiddleName ??= string.Empty;

        if (string.IsNullOrWhiteSpace(employee.EmployeeId))
            employee.EmployeeId = await NextEmployeeIdAsync(ct);
        else if (await db.Employees.AnyAsync(e => e.EmployeeId == employee.EmployeeId, ct))
            throw new BusinessRuleException($"Employee Id '{employee.EmployeeId}' sudah dipakai.");

        db.Employees.Add(employee);
        await db.SaveChangesAsync(ct);
        return employee;
    }

    public async Task<bool> UpdateAsync(Employee employee, CancellationToken ct = default, bool canChangeEmployeeId = true)
    {
        var existing = await db.Employees.FirstOrDefaultAsync(e => e.EmpNumber == employee.EmpNumber, ct);
        if (existing is null) return false;

        if (canChangeEmployeeId && !string.IsNullOrWhiteSpace(employee.EmployeeId) &&
            await db.Employees.AnyAsync(e => e.EmployeeId == employee.EmployeeId && e.EmpNumber != employee.EmpNumber, ct))
            throw new BusinessRuleException($"Employee Id '{employee.EmployeeId}' sudah dipakai.");
        if (employee.NationalityId.HasValue && !await db.Nationalities.AnyAsync(n => n.Id == employee.NationalityId, ct))
            throw new BusinessRuleException("Nationality tidak valid.");

        // Tab Personal Details saja. Contact & Job punya tab sendiri (EmployeeProfileService).
        // ESS tidak bisa mengubah Employee Id-nya sendiri.
        if (canChangeEmployeeId) existing.EmployeeId = employee.EmployeeId;
        existing.FirstName = employee.FirstName;
        existing.MiddleName = employee.MiddleName ?? string.Empty;
        existing.LastName = employee.LastName;
        existing.NickName = employee.NickName;
        existing.Birthday = employee.Birthday;
        existing.Gender = employee.Gender;
        existing.MaritalStatus = employee.MaritalStatus;
        existing.NationalityId = employee.NationalityId;
        existing.OtherId = employee.OtherId;
        existing.DriverLicenseNumber = employee.DriverLicenseNumber;
        existing.DriverLicenseExpiry = employee.DriverLicenseExpiry;
        existing.MilitaryService = employee.MilitaryService;
        existing.Smoker = employee.Smoker;

        await db.SaveChangesAsync(ct);
        return true;
    }

    /// <summary>
    /// Hapus permanen. Gagal (DbUpdateException) bila employee masih direferensikan
    /// data lain (user, cuti, gaji, dll.) karena FK di database.
    /// </summary>
    public async Task<bool> DeleteAsync(int empNumber, CancellationToken ct = default)
    {
        var employee = await db.Employees.FirstOrDefaultAsync(e => e.EmpNumber == empNumber, ct);
        if (employee is null) return false;

        if (await db.Users.AnyAsync(u => u.EmpNumber == empNumber && !u.Deleted, ct))
            throw new BusinessRuleException("Employee masih memiliki user login aktif. Hapus/nonaktifkan user terlebih dahulu.");

        db.Employees.Remove(employee);
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException)
        {
            throw new BusinessRuleException("Employee tidak bisa dihapus karena masih memiliki data terkait (cuti, gaji, absensi, dll.).");
        }
        return true;
    }

    /// <summary>Employee Id berikutnya: angka terbesar + 1, dipad 4 digit (format default OrangeHRM "0001").</summary>
    private async Task<string> NextEmployeeIdAsync(CancellationToken ct)
    {
        var ids = await db.Employees.AsNoTracking()
            .Where(e => e.EmployeeId != null)
            .Select(e => e.EmployeeId!)
            .ToListAsync(ct);
        var max = ids.Select(i => int.TryParse(i, out var n) ? n : 0).DefaultIfEmpty(0).Max();
        return (max + 1).ToString("D4");
    }
}
