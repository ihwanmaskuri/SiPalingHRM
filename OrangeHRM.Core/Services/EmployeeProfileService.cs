using Microsoft.EntityFrameworkCore;
using OrangeHRM.Core.Models;
using OrangeHRM.Data;
using OrangeHRM.Entities;

namespace OrangeHRM.Core.Services;

/// <summary>Tab-tab PIM selain Personal Details &amp; Salary.</summary>
public interface IEmployeeProfileService
{
    // Contact
    Task<ContactInput> GetContactAsync(int empNumber, CancellationToken ct = default);
    Task SaveContactAsync(int empNumber, ContactInput input, CancellationToken ct = default);

    // Emergency contacts / dependents / immigration
    Task<List<EmergencyContact>> GetEmergencyContactsAsync(int empNumber, CancellationToken ct = default);
    Task<EmergencyContact> SaveEmergencyContactAsync(EmergencyContact input, CancellationToken ct = default);
    Task<bool> DeleteEmergencyContactAsync(int empNumber, decimal seqNo, CancellationToken ct = default);

    Task<List<Dependent>> GetDependentsAsync(int empNumber, CancellationToken ct = default);
    Task<Dependent> SaveDependentAsync(Dependent input, CancellationToken ct = default);
    Task<bool> DeleteDependentAsync(int empNumber, decimal seqNo, CancellationToken ct = default);

    Task<List<ImmigrationRecord>> GetImmigrationAsync(int empNumber, CancellationToken ct = default);
    Task<ImmigrationRecord> SaveImmigrationAsync(ImmigrationRecord input, CancellationToken ct = default);
    Task<bool> DeleteImmigrationAsync(int empNumber, decimal seqNo, CancellationToken ct = default);

    // Job
    Task<JobInfo> GetJobAsync(int empNumber, CancellationToken ct = default);
    Task SaveJobAsync(int empNumber, JobInput input, CancellationToken ct = default);
    Task TerminateAsync(int empNumber, TerminationInput input, CancellationToken ct = default);
    Task ActivateAsync(int empNumber, CancellationToken ct = default);
    Task<List<TerminationReason>> GetTerminationReasonsAsync(CancellationToken ct = default);

    // Report-to
    Task<ReportToInfo> GetReportToAsync(int empNumber, CancellationToken ct = default);
    Task<List<ReportingMethod>> GetReportingMethodsAsync(CancellationToken ct = default);
    Task AddReportToAsync(int supervisorEmpNumber, int subordinateEmpNumber, int methodId, CancellationToken ct = default);
    Task<bool> RemoveReportToAsync(int supervisorEmpNumber, int subordinateEmpNumber, CancellationToken ct = default);

    // Qualifications
    Task<List<WorkExperience>> GetWorkExperienceAsync(int empNumber, CancellationToken ct = default);
    Task<WorkExperience> SaveWorkExperienceAsync(WorkExperience input, CancellationToken ct = default);
    Task<bool> DeleteWorkExperienceAsync(int empNumber, decimal seqNo, CancellationToken ct = default);

    Task<List<EmpEducation>> GetEducationAsync(int empNumber, CancellationToken ct = default);
    Task<EmpEducation> SaveEducationAsync(EmpEducation input, CancellationToken ct = default);
    Task<bool> DeleteEducationAsync(int empNumber, int id, CancellationToken ct = default);

    Task<List<EmpSkill>> GetSkillsAsync(int empNumber, CancellationToken ct = default);
    Task SaveSkillAsync(EmpSkill input, CancellationToken ct = default);
    Task<bool> DeleteSkillAsync(int empNumber, int skillId, CancellationToken ct = default);

    Task<List<EmpLanguage>> GetLanguagesAsync(int empNumber, CancellationToken ct = default);
    Task SaveLanguageAsync(EmpLanguage input, CancellationToken ct = default);
    Task<bool> DeleteLanguageAsync(int empNumber, int languageId, short fluency, CancellationToken ct = default);

    Task<List<EmpLicense>> GetLicensesAsync(int empNumber, CancellationToken ct = default);
    Task SaveLicenseAsync(EmpLicense input, CancellationToken ct = default);
    Task<bool> DeleteLicenseAsync(int empNumber, int licenseId, CancellationToken ct = default);

    // Memberships
    Task<List<EmpMembership>> GetMembershipsAsync(int empNumber, CancellationToken ct = default);
    Task<EmpMembership> SaveMembershipAsync(EmpMembership input, CancellationToken ct = default);
    Task<bool> DeleteMembershipAsync(int empNumber, int id, CancellationToken ct = default);
}

public class EmployeeProfileService(OrangeHRMContext db) : IEmployeeProfileService
{
    // ======================= Contact =======================
    public async Task<ContactInput> GetContactAsync(int empNumber, CancellationToken ct = default)
    {
        var e = await GetEmployeeAsync(empNumber, ct, tracking: false);
        return new ContactInput
        {
            Street1 = e.Street1, Street2 = e.Street2, City = e.City, Province = e.Province, ZipCode = e.ZipCode,
            CountryCode = e.CountryCode, HomeTelephone = e.HomeTelephone, Mobile = e.Mobile, WorkTelephone = e.WorkTelephone,
            WorkEmail = e.WorkEmail, OtherEmail = e.OtherEmail,
        };
    }

    public async Task SaveContactAsync(int empNumber, ContactInput input, CancellationToken ct = default)
    {
        var e = await GetEmployeeAsync(empNumber, ct);
        var work = Clean(input.WorkEmail);
        var other = Clean(input.OtherEmail);
        if (work is not null && other is not null && string.Equals(work, other, StringComparison.OrdinalIgnoreCase))
            throw new BusinessRuleException("Work Email dan Other Email tidak boleh sama.");
        if (work is not null && await db.Employees.AnyAsync(x => x.EmpNumber != empNumber && (x.WorkEmail == work || x.OtherEmail == work), ct))
            throw new BusinessRuleException($"Email {work} sudah dipakai employee lain.");
        if (other is not null && await db.Employees.AnyAsync(x => x.EmpNumber != empNumber && (x.WorkEmail == other || x.OtherEmail == other), ct))
            throw new BusinessRuleException($"Email {other} sudah dipakai employee lain.");

        e.Street1 = Clean(input.Street1); e.Street2 = Clean(input.Street2); e.City = Clean(input.City);
        e.Province = Clean(input.Province); e.ZipCode = Clean(input.ZipCode); e.CountryCode = Clean(input.CountryCode);
        e.HomeTelephone = Clean(input.HomeTelephone); e.Mobile = Clean(input.Mobile); e.WorkTelephone = Clean(input.WorkTelephone);
        e.WorkEmail = work; e.OtherEmail = other;
        await db.SaveChangesAsync(ct);
    }

    // ======================= Emergency contacts =======================
    public Task<List<EmergencyContact>> GetEmergencyContactsAsync(int empNumber, CancellationToken ct = default) =>
        db.EmergencyContacts.AsNoTracking().Where(x => x.EmpNumber == empNumber).OrderBy(x => x.SeqNo).ToListAsync(ct);

    public async Task<EmergencyContact> SaveEmergencyContactAsync(EmergencyContact input, CancellationToken ct = default)
    {
        await EnsureEmployeeAsync(input.EmpNumber, ct);
        var name = Required(input.Name, "Name");
        var rel = Required(input.Relationship, "Relationship");
        if (Clean(input.HomePhone) is null && Clean(input.MobilePhone) is null && Clean(input.OfficePhone) is null)
            throw new BusinessRuleException("Isi minimal satu nomor telepon.");

        var row = await UpsertSeqAsync(db.EmergencyContacts, input.EmpNumber, input.SeqNo, 99, x => x.EmpNumber, x => x.SeqNo,
            (emp, seq) => new EmergencyContact { EmpNumber = emp, SeqNo = seq }, ct);
        row.Name = name; row.Relationship = rel;
        row.HomePhone = Clean(input.HomePhone); row.MobilePhone = Clean(input.MobilePhone); row.OfficePhone = Clean(input.OfficePhone);
        await db.SaveChangesAsync(ct);
        return row;
    }

    public Task<bool> DeleteEmergencyContactAsync(int empNumber, decimal seqNo, CancellationToken ct = default) =>
        DeleteWhereAsync(db.EmergencyContacts.Where(x => x.EmpNumber == empNumber && x.SeqNo == seqNo), ct);

    // ======================= Dependents =======================
    public Task<List<Dependent>> GetDependentsAsync(int empNumber, CancellationToken ct = default) =>
        db.Dependents.AsNoTracking().Where(x => x.EmpNumber == empNumber).OrderBy(x => x.SeqNo).ToListAsync(ct);

    public async Task<Dependent> SaveDependentAsync(Dependent input, CancellationToken ct = default)
    {
        await EnsureEmployeeAsync(input.EmpNumber, ct);
        var name = Required(input.Name, "Name");
        var type = (input.RelationshipType ?? "").ToLowerInvariant();
        if (type is not (Dependent.Child or Dependent.Other)) throw new BusinessRuleException("Relationship harus Child atau Other.");
        var rel = type == Dependent.Other ? Required(input.Relationship, "Please Specify") : null;
        if (input.DateOfBirth > DateTime.Today) throw new BusinessRuleException("Tanggal lahir tidak boleh di masa depan.");

        var row = await UpsertSeqAsync(db.Dependents, input.EmpNumber, input.SeqNo, 99, x => x.EmpNumber, x => x.SeqNo,
            (emp, seq) => new Dependent { EmpNumber = emp, SeqNo = seq }, ct);
        row.Name = name; row.RelationshipType = type; row.Relationship = rel; row.DateOfBirth = input.DateOfBirth?.Date;
        await db.SaveChangesAsync(ct);
        return row;
    }

    public Task<bool> DeleteDependentAsync(int empNumber, decimal seqNo, CancellationToken ct = default) =>
        DeleteWhereAsync(db.Dependents.Where(x => x.EmpNumber == empNumber && x.SeqNo == seqNo), ct);

    // ======================= Immigration =======================
    public Task<List<ImmigrationRecord>> GetImmigrationAsync(int empNumber, CancellationToken ct = default) =>
        db.ImmigrationRecords.AsNoTracking().Where(x => x.EmpNumber == empNumber).OrderBy(x => x.SeqNo).ToListAsync(ct);

    public async Task<ImmigrationRecord> SaveImmigrationAsync(ImmigrationRecord input, CancellationToken ct = default)
    {
        await EnsureEmployeeAsync(input.EmpNumber, ct);
        var number = Required(input.Number, "Number");
        if (input.Type is not (1 or 2)) throw new BusinessRuleException("Document harus Passport atau Visa.");
        if (input.IssuedDate.HasValue && input.ExpiryDate.HasValue && input.ExpiryDate < input.IssuedDate)
            throw new BusinessRuleException("Expiry Date harus setelah Issued Date.");

        var row = await UpsertSeqAsync(db.ImmigrationRecords, input.EmpNumber, input.SeqNo, 99, x => x.EmpNumber, x => x.SeqNo,
            (emp, seq) => new ImmigrationRecord { EmpNumber = emp, SeqNo = seq }, ct);
        row.Number = number; row.Type = input.Type; row.IssuedDate = input.IssuedDate?.Date; row.ExpiryDate = input.ExpiryDate?.Date;
        row.EligibleStatus = Clean(input.EligibleStatus); row.ReviewDate = input.ReviewDate?.Date;
        row.CountryCode = Clean(input.CountryCode); row.Comments = Clean(input.Comments);
        await db.SaveChangesAsync(ct);
        return row;
    }

    public Task<bool> DeleteImmigrationAsync(int empNumber, decimal seqNo, CancellationToken ct = default) =>
        DeleteWhereAsync(db.ImmigrationRecords.Where(x => x.EmpNumber == empNumber && x.SeqNo == seqNo), ct);

    // ======================= Job =======================
    public async Task<JobInfo> GetJobAsync(int empNumber, CancellationToken ct = default)
    {
        var e = await db.Employees.AsNoTracking().Include(x => x.Termination).ThenInclude(t => t!.Reason)
                    .FirstOrDefaultAsync(x => x.EmpNumber == empNumber && x.PurgedAt == null, ct)
                ?? throw new BusinessRuleException("Employee tidak ditemukan.");
        var location = await db.EmpLocations.AsNoTracking().Where(l => l.EmpNumber == empNumber).Select(l => (int?)l.LocationId).FirstOrDefaultAsync(ct);
        var contract = await db.EmpContracts.AsNoTracking().Where(c => c.EmpNumber == empNumber).OrderByDescending(c => c.SeqNo).FirstOrDefaultAsync(ct);

        return new JobInfo(new JobInput
        {
            JoinedDate = e.JoinedDate, JobTitleId = e.JobTitleId, JobCategoryId = e.JobCategoryId, SubunitId = e.SubunitId,
            EmploymentStatusId = e.EmploymentStatusId, LocationId = location,
            ContractStart = contract?.StartDate, ContractEnd = contract?.EndDate,
        }, e.Termination);
    }

    public async Task SaveJobAsync(int empNumber, JobInput input, CancellationToken ct = default)
    {
        var e = await GetEmployeeAsync(empNumber, ct);
        if (input.JobTitleId.HasValue && !await db.JobTitles.AnyAsync(j => j.Id == input.JobTitleId && j.IsDeleted != true, ct))
            throw new BusinessRuleException("Job title tidak valid.");
        if (input.EmploymentStatusId.HasValue && !await db.EmploymentStatuses.AnyAsync(s => s.Id == input.EmploymentStatusId, ct))
            throw new BusinessRuleException("Employment status tidak valid.");
        if (input.JobCategoryId.HasValue && !await db.JobCategories.AnyAsync(c => c.Id == input.JobCategoryId, ct))
            throw new BusinessRuleException("Job category tidak valid.");
        if (input.SubunitId.HasValue && !await db.Subunits.AnyAsync(s => s.Id == input.SubunitId, ct))
            throw new BusinessRuleException("Sub unit tidak valid.");
        if (input.LocationId.HasValue && !await db.Locations.AnyAsync(l => l.Id == input.LocationId, ct))
            throw new BusinessRuleException("Lokasi tidak valid.");
        if (input.ContractStart.HasValue && input.ContractEnd.HasValue && input.ContractEnd < input.ContractStart)
            throw new BusinessRuleException("Contract End Date harus setelah Contract Start Date.");

        e.JoinedDate = input.JoinedDate?.Date;
        e.JobTitleId = input.JobTitleId;
        e.JobCategoryId = input.JobCategoryId;
        e.SubunitId = input.SubunitId;
        e.EmploymentStatusId = input.EmploymentStatusId;

        // Satu lokasi per employee (seperti OrangeHRM 5)
        var locations = await db.EmpLocations.Where(l => l.EmpNumber == empNumber).ToListAsync(ct);
        if (locations.Count != 1 || locations[0].LocationId != input.LocationId)
        {
            db.EmpLocations.RemoveRange(locations);
            if (input.LocationId is int loc) db.EmpLocations.Add(new EmpLocation { EmpNumber = empNumber, LocationId = loc });
        }

        // Kontrak: simpan sebagai satu periode (seq 1)
        var contracts = await db.EmpContracts.Where(c => c.EmpNumber == empNumber).ToListAsync(ct);
        if (input.ContractStart is null && input.ContractEnd is null)
            db.EmpContracts.RemoveRange(contracts);
        else
        {
            var c = contracts.OrderBy(x => x.SeqNo).FirstOrDefault();
            if (c is null) db.EmpContracts.Add(c = new EmpContract { EmpNumber = empNumber, SeqNo = 1 });
            c.StartDate = input.ContractStart?.Date;
            c.EndDate = input.ContractEnd?.Date;
            db.EmpContracts.RemoveRange(contracts.Where(x => x != c));
        }
        await db.SaveChangesAsync(ct);
    }

    public async Task TerminateAsync(int empNumber, TerminationInput input, CancellationToken ct = default)
    {
        var e = await GetEmployeeAsync(empNumber, ct);
        if (e.TerminationId is not null) throw new BusinessRuleException("Employee sudah diterminasi.");
        if (input.ReasonId is null || !await db.TerminationReasons.AnyAsync(r => r.Id == input.ReasonId, ct))
            throw new BusinessRuleException("Alasan terminasi tidak valid.");
        if (input.Date is null) throw new BusinessRuleException("Tanggal terminasi wajib diisi.");

        // Satu SaveChanges: EF menyisipkan ohrm_emp_termination dulu lalu mengisi hs_hr_employee.termination_id.
        e.Termination = new EmpTermination { EmpNumber = empNumber, ReasonId = input.ReasonId, TerminationDate = input.Date.Value.Date, Note = Clean(input.Note) };
        await db.SaveChangesAsync(ct);
    }

    /// <summary>Aktifkan kembali employee (hapus data terminasi), seperti tombol "Activate Employment" OrangeHRM.</summary>
    public async Task ActivateAsync(int empNumber, CancellationToken ct = default)
    {
        var e = await GetEmployeeAsync(empNumber, ct);
        if (e.TerminationId is not int tid) throw new BusinessRuleException("Employee tidak dalam status terminasi.");
        var t = await db.EmpTerminations.FirstOrDefaultAsync(x => x.Id == tid, ct);
        e.TerminationId = null;
        if (t is not null) db.EmpTerminations.Remove(t);
        await db.SaveChangesAsync(ct); // EF mengosongkan FK employee sebelum menghapus baris terminasi
    }

    public Task<List<TerminationReason>> GetTerminationReasonsAsync(CancellationToken ct = default) =>
        db.TerminationReasons.AsNoTracking().OrderBy(r => r.Name).ToListAsync(ct);

    // ======================= Report-to =======================
    public async Task<ReportToInfo> GetReportToAsync(int empNumber, CancellationToken ct = default)
    {
        var methods = await db.ReportingMethods.AsNoTracking().ToDictionaryAsync(m => m.Id, m => m.Name, ct);
        var rows = await db.EmpReportTos.AsNoTracking()
            .Where(r => r.SupervisorEmpNumber == empNumber || r.SubordinateEmpNumber == empNumber)
            .ToListAsync(ct);
        var ids = rows.SelectMany(r => new[] { r.SupervisorEmpNumber, r.SubordinateEmpNumber }).Distinct().ToList();
        var names = await db.Employees.AsNoTracking().Where(e => ids.Contains(e.EmpNumber))
            .ToDictionaryAsync(e => e.EmpNumber, e => e.FirstName + " " + e.LastName, ct);

        ReportToItem Item(int emp, int method) =>
            new(emp, names.GetValueOrDefault(emp) ?? $"#{emp}", method, methods.GetValueOrDefault(method) ?? "-");

        return new ReportToInfo(
            rows.Where(r => r.SubordinateEmpNumber == empNumber).Select(r => Item(r.SupervisorEmpNumber, r.ReportingMode)).OrderBy(x => x.Name).ToList(),
            rows.Where(r => r.SupervisorEmpNumber == empNumber).Select(r => Item(r.SubordinateEmpNumber, r.ReportingMode)).OrderBy(x => x.Name).ToList());
    }

    public Task<List<ReportingMethod>> GetReportingMethodsAsync(CancellationToken ct = default) =>
        db.ReportingMethods.AsNoTracking().OrderBy(m => m.Id).ToListAsync(ct);

    public async Task AddReportToAsync(int supervisorEmpNumber, int subordinateEmpNumber, int methodId, CancellationToken ct = default)
    {
        if (supervisorEmpNumber == subordinateEmpNumber) throw new BusinessRuleException("Employee tidak bisa menjadi atasan dirinya sendiri.");
        await EnsureEmployeeAsync(supervisorEmpNumber, ct);
        await EnsureEmployeeAsync(subordinateEmpNumber, ct);
        if (!await db.ReportingMethods.AnyAsync(m => m.Id == methodId, ct)) throw new BusinessRuleException("Reporting method tidak valid.");

        var existing = await db.EmpReportTos.Where(r => r.SupervisorEmpNumber == supervisorEmpNumber && r.SubordinateEmpNumber == subordinateEmpNumber).ToListAsync(ct);

        // Cegah siklus: atasan baru tidak boleh merupakan bawahan (langsung/tidak langsung) dari subordinate.
        var all = await db.EmpReportTos.AsNoTracking().Select(r => new { r.SupervisorEmpNumber, r.SubordinateEmpNumber }).ToListAsync(ct);
        var bySup = all.ToLookup(r => r.SupervisorEmpNumber, r => r.SubordinateEmpNumber);
        var seen = new HashSet<int>();
        var queue = new Queue<int>(new[] { subordinateEmpNumber });
        while (queue.Count > 0)
        {
            foreach (var s in bySup[queue.Dequeue()])
            {
                if (s == supervisorEmpNumber) throw new BusinessRuleException("Relasi ini membuat siklus atasan-bawahan.");
                if (seen.Add(s)) queue.Enqueue(s);
            }
        }

        // Satu relasi per pasangan; ganti metode bila sudah ada.
        db.EmpReportTos.RemoveRange(existing);
        await db.SaveChangesAsync(ct);
        db.EmpReportTos.Add(new EmpReportTo { SupervisorEmpNumber = supervisorEmpNumber, SubordinateEmpNumber = subordinateEmpNumber, ReportingMode = methodId });
        await db.SaveChangesAsync(ct);
    }

    public Task<bool> RemoveReportToAsync(int supervisorEmpNumber, int subordinateEmpNumber, CancellationToken ct = default) =>
        DeleteWhereAsync(db.EmpReportTos.Where(r => r.SupervisorEmpNumber == supervisorEmpNumber && r.SubordinateEmpNumber == subordinateEmpNumber), ct);

    // ======================= Qualifications =======================
    public Task<List<WorkExperience>> GetWorkExperienceAsync(int empNumber, CancellationToken ct = default) =>
        db.WorkExperiences.AsNoTracking().Where(x => x.EmpNumber == empNumber).OrderByDescending(x => x.FromDate).ToListAsync(ct);

    public async Task<WorkExperience> SaveWorkExperienceAsync(WorkExperience input, CancellationToken ct = default)
    {
        await EnsureEmployeeAsync(input.EmpNumber, ct);
        var employer = Required(input.Employer, "Company");
        var title = Required(input.JobTitle, "Job Title");
        if (input.FromDate.HasValue && input.ToDate.HasValue && input.ToDate < input.FromDate)
            throw new BusinessRuleException("Tanggal 'To' harus setelah 'From'.");

        var row = await UpsertSeqAsync(db.WorkExperiences, input.EmpNumber, input.SeqNo, 9_999_999_999m, x => x.EmpNumber, x => x.SeqNo,
            (emp, seq) => new WorkExperience { EmpNumber = emp, SeqNo = seq }, ct);
        row.Employer = employer; row.JobTitle = title; row.FromDate = input.FromDate?.Date; row.ToDate = input.ToDate?.Date;
        row.Comments = Clean(input.Comments); row.Internal ??= 0;
        await db.SaveChangesAsync(ct);
        return row;
    }

    public Task<bool> DeleteWorkExperienceAsync(int empNumber, decimal seqNo, CancellationToken ct = default) =>
        DeleteWhereAsync(db.WorkExperiences.Where(x => x.EmpNumber == empNumber && x.SeqNo == seqNo), ct);

    public Task<List<EmpEducation>> GetEducationAsync(int empNumber, CancellationToken ct = default) =>
        db.EmpEducations.AsNoTracking().Include(x => x.Education).Where(x => x.EmpNumber == empNumber).OrderByDescending(x => x.Year).ToListAsync(ct);

    public async Task<EmpEducation> SaveEducationAsync(EmpEducation input, CancellationToken ct = default)
    {
        await EnsureEmployeeAsync(input.EmpNumber, ct);
        if (!await db.Educations.AnyAsync(e => e.Id == input.EducationId, ct)) throw new BusinessRuleException("Level pendidikan tidak valid.");
        if (input.Year is < 1900m or > 2100m) throw new BusinessRuleException("Tahun tidak valid.");
        if (input.StartDate.HasValue && input.EndDate.HasValue && input.EndDate < input.StartDate)
            throw new BusinessRuleException("End Date harus setelah Start Date.");

        EmpEducation row;
        if (input.Id == 0) db.EmpEducations.Add(row = new EmpEducation { EmpNumber = input.EmpNumber });
        else row = await db.EmpEducations.FirstOrDefaultAsync(x => x.Id == input.Id && x.EmpNumber == input.EmpNumber, ct)
                   ?? throw new BusinessRuleException("Data pendidikan tidak ditemukan.");
        row.EducationId = input.EducationId; row.Institute = Clean(input.Institute); row.Major = Clean(input.Major);
        row.Year = input.Year; row.Score = Clean(input.Score); row.StartDate = input.StartDate?.Date; row.EndDate = input.EndDate?.Date;
        await db.SaveChangesAsync(ct);
        return row;
    }

    public Task<bool> DeleteEducationAsync(int empNumber, int id, CancellationToken ct = default) =>
        DeleteWhereAsync(db.EmpEducations.Where(x => x.EmpNumber == empNumber && x.Id == id), ct);

    public Task<List<EmpSkill>> GetSkillsAsync(int empNumber, CancellationToken ct = default) =>
        db.EmpSkills.AsNoTracking().Include(x => x.Skill).Where(x => x.EmpNumber == empNumber).ToListAsync(ct);

    public async Task SaveSkillAsync(EmpSkill input, CancellationToken ct = default)
    {
        await EnsureEmployeeAsync(input.EmpNumber, ct);
        if (!await db.Skills.AnyAsync(s => s.Id == input.SkillId, ct)) throw new BusinessRuleException("Skill tidak valid.");
        if (input.YearsOfExperience is < 0m or > 99m) throw new BusinessRuleException("Years of Experience 0-99.");

        var row = await db.EmpSkills.FirstOrDefaultAsync(x => x.EmpNumber == input.EmpNumber && x.SkillId == input.SkillId, ct);
        if (row is null) db.EmpSkills.Add(row = new EmpSkill { EmpNumber = input.EmpNumber, SkillId = input.SkillId });
        row.YearsOfExperience = input.YearsOfExperience;
        row.Comments = Clean(input.Comments) ?? string.Empty;
        await db.SaveChangesAsync(ct);
    }

    public Task<bool> DeleteSkillAsync(int empNumber, int skillId, CancellationToken ct = default) =>
        DeleteWhereAsync(db.EmpSkills.Where(x => x.EmpNumber == empNumber && x.SkillId == skillId), ct);

    public Task<List<EmpLanguage>> GetLanguagesAsync(int empNumber, CancellationToken ct = default) =>
        db.EmpLanguages.AsNoTracking().Include(x => x.Language).Where(x => x.EmpNumber == empNumber).OrderBy(x => x.LanguageId).ThenBy(x => x.Fluency).ToListAsync(ct);

    public async Task SaveLanguageAsync(EmpLanguage input, CancellationToken ct = default)
    {
        await EnsureEmployeeAsync(input.EmpNumber, ct);
        if (!await db.Languages.AnyAsync(l => l.Id == input.LanguageId, ct)) throw new BusinessRuleException("Bahasa tidak valid.");
        if (!EmpLanguage.Fluencies.ContainsKey(input.Fluency)) throw new BusinessRuleException("Fluency tidak valid.");
        if (input.Competency is short c && !EmpLanguage.Competencies.ContainsKey(c)) throw new BusinessRuleException("Competency tidak valid.");

        var row = await db.EmpLanguages.FirstOrDefaultAsync(x => x.EmpNumber == input.EmpNumber && x.LanguageId == input.LanguageId && x.Fluency == input.Fluency, ct);
        if (row is null) db.EmpLanguages.Add(row = new EmpLanguage { EmpNumber = input.EmpNumber, LanguageId = input.LanguageId, Fluency = input.Fluency });
        row.Competency = input.Competency;
        row.Comments = Clean(input.Comments);
        await db.SaveChangesAsync(ct);
    }

    public Task<bool> DeleteLanguageAsync(int empNumber, int languageId, short fluency, CancellationToken ct = default) =>
        DeleteWhereAsync(db.EmpLanguages.Where(x => x.EmpNumber == empNumber && x.LanguageId == languageId && x.Fluency == fluency), ct);

    public Task<List<EmpLicense>> GetLicensesAsync(int empNumber, CancellationToken ct = default) =>
        db.EmpLicenses.AsNoTracking().Include(x => x.License).Where(x => x.EmpNumber == empNumber).ToListAsync(ct);

    public async Task SaveLicenseAsync(EmpLicense input, CancellationToken ct = default)
    {
        await EnsureEmployeeAsync(input.EmpNumber, ct);
        if (!await db.Licenses.AnyAsync(l => l.Id == input.LicenseId, ct)) throw new BusinessRuleException("License tidak valid.");
        if (input.IssuedDate.HasValue && input.ExpiryDate.HasValue && input.ExpiryDate < input.IssuedDate)
            throw new BusinessRuleException("Expiry Date harus setelah Issued Date.");

        var row = await db.EmpLicenses.FirstOrDefaultAsync(x => x.EmpNumber == input.EmpNumber && x.LicenseId == input.LicenseId, ct);
        if (row is null) db.EmpLicenses.Add(row = new EmpLicense { EmpNumber = input.EmpNumber, LicenseId = input.LicenseId });
        row.LicenseNumber = Clean(input.LicenseNumber); row.IssuedDate = input.IssuedDate?.Date; row.ExpiryDate = input.ExpiryDate?.Date;
        await db.SaveChangesAsync(ct);
    }

    public Task<bool> DeleteLicenseAsync(int empNumber, int licenseId, CancellationToken ct = default) =>
        DeleteWhereAsync(db.EmpLicenses.Where(x => x.EmpNumber == empNumber && x.LicenseId == licenseId), ct);

    // ======================= Memberships =======================
    public Task<List<EmpMembership>> GetMembershipsAsync(int empNumber, CancellationToken ct = default) =>
        db.EmpMemberships.AsNoTracking().Include(x => x.Membership).Where(x => x.EmpNumber == empNumber).ToListAsync(ct);

    public async Task<EmpMembership> SaveMembershipAsync(EmpMembership input, CancellationToken ct = default)
    {
        await EnsureEmployeeAsync(input.EmpNumber, ct);
        if (!await db.Memberships.AnyAsync(m => m.Id == input.MembershipId, ct)) throw new BusinessRuleException("Membership tidak valid.");
        if (input.PaidBy is not (null or "" or "Company" or "Individual")) throw new BusinessRuleException("Subscription Paid By harus Company atau Individual.");
        if (input.Amount < 0) throw new BusinessRuleException("Subscription Amount tidak boleh negatif.");
        if (input.CommenceDate.HasValue && input.RenewalDate.HasValue && input.RenewalDate < input.CommenceDate)
            throw new BusinessRuleException("Renewal Date harus setelah Commence Date.");
        if (await db.EmpMemberships.AnyAsync(x => x.EmpNumber == input.EmpNumber && x.MembershipId == input.MembershipId && x.Id != input.Id, ct))
            throw new BusinessRuleException("Membership ini sudah ditambahkan.");

        EmpMembership row;
        if (input.Id == 0) db.EmpMemberships.Add(row = new EmpMembership { EmpNumber = input.EmpNumber });
        else row = await db.EmpMemberships.FirstOrDefaultAsync(x => x.Id == input.Id && x.EmpNumber == input.EmpNumber, ct)
                   ?? throw new BusinessRuleException("Data membership tidak ditemukan.");
        row.MembershipId = input.MembershipId; row.PaidBy = Clean(input.PaidBy); row.Amount = input.Amount;
        row.Currency = Clean(input.Currency); row.CommenceDate = input.CommenceDate?.Date; row.RenewalDate = input.RenewalDate?.Date;
        await db.SaveChangesAsync(ct);
        return row;
    }

    public Task<bool> DeleteMembershipAsync(int empNumber, int id, CancellationToken ct = default) =>
        DeleteWhereAsync(db.EmpMemberships.Where(x => x.EmpNumber == empNumber && x.Id == id), ct);

    // ======================= Helpers =======================
    private async Task<Employee> GetEmployeeAsync(int empNumber, CancellationToken ct, bool tracking = true)
    {
        var q = tracking ? db.Employees : db.Employees.AsNoTracking();
        return await q.FirstOrDefaultAsync(e => e.EmpNumber == empNumber && e.PurgedAt == null, ct)
               ?? throw new BusinessRuleException("Employee tidak ditemukan.");
    }

    private async Task EnsureEmployeeAsync(int empNumber, CancellationToken ct)
    {
        if (!await db.Employees.AnyAsync(e => e.EmpNumber == empNumber && e.PurgedAt == null, ct))
            throw new BusinessRuleException("Employee tidak ditemukan.");
    }

    /// <summary>Ambil baris (emp, seq) untuk update, atau buat baris baru dengan seq = max + 1 bila seq = 0.</summary>
    private static async Task<T> UpsertSeqAsync<T>(DbSet<T> set, int empNumber, decimal seqNo, decimal maxSeq,
        System.Linq.Expressions.Expression<Func<T, int>> empSelector, System.Linq.Expressions.Expression<Func<T, decimal>> seqSelector,
        Func<int, decimal, T> factory, CancellationToken ct) where T : class
    {
        var rows = await set.Where(EqualsExpr(empSelector, empNumber)).ToListAsync(ct);
        var seqOf = seqSelector.Compile();
        if (seqNo > 0)
            return rows.FirstOrDefault(r => seqOf(r) == seqNo) ?? throw new BusinessRuleException("Data tidak ditemukan.");

        var next = rows.Count == 0 ? 1 : rows.Max(seqOf) + 1;
        if (next > maxSeq) throw new BusinessRuleException("Jumlah data sudah mencapai batas maksimum.");
        var row = factory(empNumber, next);
        set.Add(row);
        return row;
    }

    private static System.Linq.Expressions.Expression<Func<T, bool>> EqualsExpr<T>(System.Linq.Expressions.Expression<Func<T, int>> selector, int value) =>
        System.Linq.Expressions.Expression.Lambda<Func<T, bool>>(
            System.Linq.Expressions.Expression.Equal(selector.Body, System.Linq.Expressions.Expression.Constant(value)), selector.Parameters);

    private async Task<bool> DeleteWhereAsync<T>(IQueryable<T> query, CancellationToken ct) where T : class
    {
        var rows = await query.ToListAsync(ct);
        if (rows.Count == 0) return false;
        db.RemoveRange(rows);
        await db.SaveChangesAsync(ct);
        return true;
    }

    private static string Required(string? value, string field) =>
        Clean(value) ?? throw new BusinessRuleException($"{field} wajib diisi.");

    private static string? Clean(string? s) => string.IsNullOrWhiteSpace(s) ? null : s.Trim();
}
