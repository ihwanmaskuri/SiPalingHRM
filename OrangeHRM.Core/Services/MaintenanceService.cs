using Microsoft.EntityFrameworkCore;
using OrangeHRM.Data;
using OrangeHRM.Entities;

namespace OrangeHRM.Core.Services;

public record PurgeCandidateItem(int EmpNumber, string Name, string? EmployeeId, DateTime? TerminatedOn);

public interface IMaintenanceService
{
    /// <summary>Past employee (sudah terminate) yang belum di-purge.</summary>
    Task<List<PurgeCandidateItem>> GetPurgeableEmployeesAsync(string? name, CancellationToken ct = default);
    /// <summary>
    /// Purge data pribadi past employee (GDPR): field pribadi dianonimkan, data detail PIM dihapus,
    /// user login dinonaktifkan, purged_at diisi. Riwayat cuti/absensi/gaji tetap untuk keperluan laporan.
    /// </summary>
    Task PurgeEmployeeAsync(int empNumber, CancellationToken ct = default);
    /// <summary>Hapus permanen semua kandidat pada sebuah vacancy.</summary>
    Task<int> PurgeCandidatesAsync(int vacancyId, CancellationToken ct = default);
    /// <summary>Semua data pribadi employee (Access Records / hak akses data GDPR).</summary>
    Task<Dictionary<string, object?>> ExportEmployeeDataAsync(int empNumber, CancellationToken ct = default);
}

public class MaintenanceService(OrangeHRMContext db, IRecruitmentService recruitment) : IMaintenanceService
{
    public const string PurgedName = "Purged";

    public async Task<List<PurgeCandidateItem>> GetPurgeableEmployeesAsync(string? name, CancellationToken ct = default)
    {
        var q = db.Employees.AsNoTracking().Where(e => e.PurgedAt == null && e.TerminationId != null);
        if (!string.IsNullOrWhiteSpace(name))
        {
            var n = name.Trim();
            q = q.Where(e => (e.FirstName + " " + e.LastName).Contains(n) || (e.EmployeeId != null && e.EmployeeId.Contains(n)));
        }
        return await q.OrderBy(e => e.FirstName).ThenBy(e => e.LastName)
            .Select(e => new PurgeCandidateItem(e.EmpNumber, e.FirstName + " " + e.LastName, e.EmployeeId,
                e.Termination != null ? (DateTime?)e.Termination.TerminationDate : null)).ToListAsync(ct);
    }

    public async Task PurgeEmployeeAsync(int empNumber, CancellationToken ct = default)
    {
        var e = await db.Employees.FirstOrDefaultAsync(x => x.EmpNumber == empNumber, ct) ?? throw new BusinessRuleException("Employee tidak ditemukan.");
        if (e.PurgedAt is not null) throw new BusinessRuleException("Employee sudah di-purge.");
        if (e.TerminationId is null) throw new BusinessRuleException("Hanya past employee (sudah terminate) yang bisa di-purge.");

        // data detail PIM
        db.EmergencyContacts.RemoveRange(await db.EmergencyContacts.Where(x => x.EmpNumber == empNumber).ToListAsync(ct));
        db.Dependents.RemoveRange(await db.Dependents.Where(x => x.EmpNumber == empNumber).ToListAsync(ct));
        db.ImmigrationRecords.RemoveRange(await db.ImmigrationRecords.Where(x => x.EmpNumber == empNumber).ToListAsync(ct));
        db.WorkExperiences.RemoveRange(await db.WorkExperiences.Where(x => x.EmpNumber == empNumber).ToListAsync(ct));
        db.EmpEducations.RemoveRange(await db.EmpEducations.Where(x => x.EmpNumber == empNumber).ToListAsync(ct));
        db.EmpSkills.RemoveRange(await db.EmpSkills.Where(x => x.EmpNumber == empNumber).ToListAsync(ct));
        db.EmpLanguages.RemoveRange(await db.EmpLanguages.Where(x => x.EmpNumber == empNumber).ToListAsync(ct));
        db.EmpLicenses.RemoveRange(await db.EmpLicenses.Where(x => x.EmpNumber == empNumber).ToListAsync(ct));
        db.EmpMemberships.RemoveRange(await db.EmpMemberships.Where(x => x.EmpNumber == empNumber).ToListAsync(ct));
        db.EmpAttachments.RemoveRange(await db.EmpAttachments.Where(x => x.EmpNumber == empNumber).ToListAsync(ct));
        db.EmpPictures.RemoveRange(await db.EmpPictures.Where(x => x.EmpNumber == empNumber).ToListAsync(ct));
        var salaryIds = await db.EmpBasicSalaries.Where(x => x.EmpNumber == empNumber).Select(x => x.Id).ToListAsync(ct);
        db.EmpDirectDebits.RemoveRange(await db.EmpDirectDebits.Where(x => salaryIds.Contains(x.SalaryId)).ToListAsync(ct));

        // anonimisasi field pribadi; job/subunit dibiarkan untuk laporan agregat
        e.FirstName = PurgedName;
        e.MiddleName = string.Empty;
        e.LastName = "Employee";
        e.NickName = null;
        e.Birthday = null;
        e.Gender = null;
        e.MaritalStatus = null;
        e.Smoker = null;
        e.NationalityId = null;
        e.OtherId = null;
        e.DriverLicenseNumber = null;
        e.DriverLicenseExpiry = null;
        e.MilitaryService = null;
        e.Street1 = e.Street2 = e.City = e.Province = e.ZipCode = e.CountryCode = null;
        e.HomeTelephone = e.Mobile = e.WorkTelephone = e.WorkEmail = e.OtherEmail = null;
        for (var i = 1; i <= 10; i++) e.SetCustom(i, null);
        e.PurgedAt = DateTime.Now;

        foreach (var u in await db.Users.Where(u => u.EmpNumber == empNumber && !u.Deleted).ToListAsync(ct))
        {
            u.Deleted = true;
            u.Status = false;
        }
        await db.SaveChangesAsync(ct);
    }

    public async Task<int> PurgeCandidatesAsync(int vacancyId, CancellationToken ct = default)
    {
        var ids = await db.JobCandidateVacancies.Where(cv => cv.VacancyId == vacancyId).Select(cv => cv.CandidateId).ToListAsync(ct);
        return ids.Count == 0 ? 0 : await recruitment.DeleteCandidatesAsync(ids, ct);
    }

    public async Task<Dictionary<string, object?>> ExportEmployeeDataAsync(int empNumber, CancellationToken ct = default)
    {
        var e = await db.Employees.AsNoTracking().Include(x => x.JobTitle).Include(x => x.Subunit).Include(x => x.Nationality)
                    .FirstOrDefaultAsync(x => x.EmpNumber == empNumber, ct) ?? throw new BusinessRuleException("Employee tidak ditemukan.");
        return new Dictionary<string, object?>
        {
            ["generatedAt"] = DateTime.Now,
            ["personalDetails"] = new
            {
                e.EmpNumber, e.EmployeeId, e.FirstName, e.MiddleName, e.LastName, e.NickName, e.Birthday, e.Gender, e.MaritalStatus,
                Nationality = e.Nationality?.Name, e.OtherId, e.DriverLicenseNumber, e.DriverLicenseExpiry, e.MilitaryService, e.Smoker,
            },
            ["contactDetails"] = new { e.Street1, e.Street2, e.City, e.Province, e.ZipCode, e.CountryCode, e.HomeTelephone, e.Mobile, e.WorkTelephone, e.WorkEmail, e.OtherEmail },
            ["job"] = new { JobTitle = e.JobTitle?.Title, Subunit = e.Subunit?.Name, e.JoinedDate, e.EmploymentStatusId, e.TerminationId, e.PurgedAt },
            ["customFields"] = Enumerable.Range(1, 10).Select(i => e.GetCustom(i)).ToList(),
            ["emergencyContacts"] = await db.EmergencyContacts.AsNoTracking().Where(x => x.EmpNumber == empNumber).ToListAsync(ct),
            ["dependents"] = await db.Dependents.AsNoTracking().Where(x => x.EmpNumber == empNumber).ToListAsync(ct),
            ["immigration"] = await db.ImmigrationRecords.AsNoTracking().Where(x => x.EmpNumber == empNumber).ToListAsync(ct),
            ["workExperience"] = await db.WorkExperiences.AsNoTracking().Where(x => x.EmpNumber == empNumber).ToListAsync(ct),
            ["education"] = await db.EmpEducations.AsNoTracking().Where(x => x.EmpNumber == empNumber).ToListAsync(ct),
            ["skills"] = await db.EmpSkills.AsNoTracking().Where(x => x.EmpNumber == empNumber).ToListAsync(ct),
            ["languages"] = await db.EmpLanguages.AsNoTracking().Where(x => x.EmpNumber == empNumber).ToListAsync(ct),
            ["licenses"] = await db.EmpLicenses.AsNoTracking().Where(x => x.EmpNumber == empNumber).ToListAsync(ct),
            ["memberships"] = await db.EmpMemberships.AsNoTracking().Where(x => x.EmpNumber == empNumber).ToListAsync(ct),
            ["salaries"] = await db.EmpBasicSalaries.AsNoTracking().Where(x => x.EmpNumber == empNumber)
                .Select(x => new { x.Id, x.SalaryComponent, x.CurrencyId, x.BasicSalary, x.PayPeriodCode, x.Comments }).ToListAsync(ct),
            ["attachments"] = await db.EmpAttachments.AsNoTracking().Where(x => x.EmpNumber == empNumber)
                .Select(x => new { x.FileName, x.Description, x.Size, x.Screen }).ToListAsync(ct),
            ["users"] = await db.Users.AsNoTracking().Where(u => u.EmpNumber == empNumber).Select(u => new { u.Id, u.UserName, u.Status, u.Deleted }).ToListAsync(ct),
        };
    }
}
