using Microsoft.EntityFrameworkCore;
using OrangeHRM.Data;
using OrangeHRM.Entities;

namespace OrangeHRM.Core.Services;

public interface IEmployeeService
{
    Task<List<Employee>> GetAllAsync(string? search = null, bool includePast = false, CancellationToken ct = default);
    Task<Employee?> GetByIdAsync(int empNumber, CancellationToken ct = default);
    Task<Employee> CreateAsync(Employee employee, CancellationToken ct = default);
    Task<bool> UpdateAsync(Employee employee, CancellationToken ct = default);
    Task<bool> DeleteAsync(int empNumber, CancellationToken ct = default);
}

public class EmployeeService(OrangeHRMContext db) : IEmployeeService
{
    public async Task<List<Employee>> GetAllAsync(string? search = null, bool includePast = false, CancellationToken ct = default)
    {
        var q = db.Employees.AsNoTracking()
            .Include(e => e.JobTitle)
            .Include(e => e.Subunit)
            .Where(e => e.PurgedAt == null);

        if (!includePast)
            q = q.Where(e => e.TerminationId == null);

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

    public async Task<bool> UpdateAsync(Employee employee, CancellationToken ct = default)
    {
        var existing = await db.Employees.FirstOrDefaultAsync(e => e.EmpNumber == employee.EmpNumber, ct);
        if (existing is null) return false;

        if (!string.IsNullOrWhiteSpace(employee.EmployeeId) &&
            await db.Employees.AnyAsync(e => e.EmployeeId == employee.EmployeeId && e.EmpNumber != employee.EmpNumber, ct))
            throw new BusinessRuleException($"Employee Id '{employee.EmployeeId}' sudah dipakai.");

        // Hanya field yang bisa diedit dari form; kolom lain di DB tidak disentuh.
        existing.EmployeeId = employee.EmployeeId;
        existing.FirstName = employee.FirstName;
        existing.MiddleName = employee.MiddleName ?? string.Empty;
        existing.LastName = employee.LastName;
        existing.Birthday = employee.Birthday;
        existing.Gender = employee.Gender;
        existing.MaritalStatus = employee.MaritalStatus;
        existing.JobTitleId = employee.JobTitleId;
        existing.SubunitId = employee.SubunitId;
        existing.Mobile = employee.Mobile;
        existing.WorkTelephone = employee.WorkTelephone;
        existing.WorkEmail = employee.WorkEmail;
        existing.OtherEmail = employee.OtherEmail;
        existing.JoinedDate = employee.JoinedDate;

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
