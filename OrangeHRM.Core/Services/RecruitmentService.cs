using Microsoft.EntityFrameworkCore;
using OrangeHRM.Data;
using OrangeHRM.Entities;

namespace OrangeHRM.Core.Services;

public class VacancySearch
{
    public int? JobTitleId { get; set; }
    public int? HiringManagerId { get; set; }
    /// <summary>null = semua, true = Active, false = Closed.</summary>
    public bool? Active { get; set; }
}

public record VacancyListItem(int Id, string Name, int JobTitleId, string? JobTitle, int? HiringManagerId, string? HiringManager,
    int? NumberOfPositions, bool Active, int CandidateCount, DateTime DefinedTime);

public class CandidateSearch
{
    public int? JobTitleId { get; set; }
    public int? VacancyId { get; set; }
    public int? HiringManagerId { get; set; }
    public string? Status { get; set; }
    public string? Name { get; set; }
    public string? Keywords { get; set; }
    public DateTime? From { get; set; }
    public DateTime? To { get; set; }
    public int? ModeOfApplication { get; set; }
}

public record CandidateListItem(int Id, string Name, string Email, int? VacancyId, string? VacancyName, string? HiringManager,
    string? Status, DateTime DateOfApplication, bool HasResume);

public class CandidateInput
{
    public string? FirstName { get; set; }
    public string? MiddleName { get; set; }
    public string? LastName { get; set; }
    public string? Email { get; set; }
    public string? ContactNumber { get; set; }
    public int? VacancyId { get; set; }
    public string? Keywords { get; set; }
    public string? Comment { get; set; }
    public DateTime? DateOfApplication { get; set; }
    public bool ConsentToKeepData { get; set; }
}

public record UploadedFile(string FileName, string? ContentType, byte[] Content);
public record ResumeInfo(int Id, string FileName, string? FileType, int FileSize);
public record InterviewInfo(int Id, string Name, DateTime? Date, TimeSpan? Time, string? Note, IReadOnlyList<int> InterviewerEmpNumbers, IReadOnlyList<string> Interviewers);
public record CandidateHistoryItem(int Id, int Action, string ActionLabel, string? VacancyName, string? PerformedBy, DateTime PerformedDate,
    string? Note, string? Interviewers);

public record CandidateDetail(JobCandidate Candidate, JobCandidateVacancy? Application, JobVacancy? Vacancy, string? HiringManager,
    ResumeInfo? Resume, IReadOnlyList<InterviewInfo> Interviews, IReadOnlyList<CandidateHistoryItem> History)
{
    public string FullName => string.Join(" ", new[] { Candidate.FirstName, Candidate.MiddleName, Candidate.LastName }.Where(s => !string.IsNullOrWhiteSpace(s)));
}

public record InterviewInput(string? Name, DateTime? Date, TimeSpan? Time, IReadOnlyCollection<int> InterviewerEmpNumbers);

/// <summary>Role workflow recruitment (nilai kolom role di ohrm_workflow_state_machine workflow 2).</summary>
public static class RecruitmentRole
{
    public const string Admin = "ADMIN", HiringManager = "HIRING MANAGER", Interviewer = "INTERVIEWER";
}

public interface IRecruitmentService
{
    // ---- Vacancy ----
    Task<List<JobVacancy>> GetVacanciesAsync(bool activeOnly = false, CancellationToken ct = default);
    Task<List<VacancyListItem>> SearchVacanciesAsync(VacancySearch search, CancellationToken ct = default);
    Task<JobVacancy?> GetVacancyAsync(int id, CancellationToken ct = default);
    Task<JobVacancy> CreateVacancyAsync(JobVacancy vacancy, CancellationToken ct = default);
    Task<JobVacancy> UpdateVacancyAsync(JobVacancy vacancy, CancellationToken ct = default);
    /// <summary>Tutup (false) atau buka kembali (true) vacancy.</summary>
    Task SetVacancyActiveAsync(int id, bool active, CancellationToken ct = default);
    /// <summary>Hanya vacancy tanpa kandidat yang bisa dihapus; selebihnya tutup saja.</summary>
    Task<int> DeleteVacanciesAsync(IReadOnlyCollection<int> ids, CancellationToken ct = default);

    // ---- Candidate ----
    Task<List<JobCandidate>> GetCandidatesAsync(CancellationToken ct = default);
    /// <param name="scopeEmpNumber">null = semua (Admin). Selain itu: kandidat vacancy yang di-manage-nya (Hiring Manager),
    /// kandidat yang di-interview-nya (Interviewer), atau yang ia tambahkan.</param>
    Task<List<CandidateListItem>> SearchCandidatesAsync(CandidateSearch search, int? scopeEmpNumber, CancellationToken ct = default);
    Task<bool> CanAccessCandidateAsync(int candidateId, int? scopeEmpNumber, CancellationToken ct = default);
    Task<CandidateDetail?> GetCandidateAsync(int id, CancellationToken ct = default);
    Task<JobCandidate> SaveCandidateAsync(int id, CandidateInput input, UploadedFile? resume, bool removeResume, int? performedBy, CancellationToken ct = default);
    Task<int> DeleteCandidatesAsync(IReadOnlyCollection<int> ids, CancellationToken ct = default);
    Task<JobCandidateAttachment?> GetResumeAsync(int candidateId, CancellationToken ct = default);

    // ---- Workflow ----
    /// <summary>Role workflow user terhadap kandidat ini (ADMIN / HIRING MANAGER / INTERVIEWER).</summary>
    Task<List<string>> GetWorkflowRolesAsync(int candidateId, int? empNumber, bool isAdmin, CancellationToken ct = default);
    Task<List<int>> GetAllowedActionsAsync(int candidateId, IReadOnlyCollection<string> roles, CancellationToken ct = default);
    /// <returns>emp_number employee baru bila aksi = Hire.</returns>
    Task<int?> PerformActionAsync(int candidateId, int action, string? note, int? performedBy, IReadOnlyCollection<string> roles,
        InterviewInput? interview = null, CancellationToken ct = default);
}

public class RecruitmentService(OrangeHRMContext db, INotificationService? notify = null) : IRecruitmentService
{
    public const int MaxResumeBytes = 1024 * 1024;
    public static readonly string[] ResumeExtensions = { ".pdf", ".doc", ".docx", ".odt", ".rtf", ".txt" };

    // ================================================================== Vacancy

    public Task<List<JobVacancy>> GetVacanciesAsync(bool activeOnly = false, CancellationToken ct = default)
    {
        var q = db.JobVacancies.AsNoTracking()
            .Include(v => v.JobTitle)
            .Include(v => v.HiringManager)
            .AsQueryable();
        if (activeOnly) q = q.Where(v => v.Status);
        return q.OrderBy(v => v.Name).ToListAsync(ct);
    }

    public async Task<List<VacancyListItem>> SearchVacanciesAsync(VacancySearch s, CancellationToken ct = default)
    {
        var q = db.JobVacancies.AsNoTracking().AsQueryable();
        if (s.JobTitleId is int jt) q = q.Where(v => v.JobTitleId == jt);
        if (s.HiringManagerId is int hm) q = q.Where(v => v.HiringManagerId == hm);
        if (s.Active is bool a) q = q.Where(v => v.Status == a);
        return await q.OrderByDescending(v => v.Status).ThenBy(v => v.Name)
            .Select(v => new VacancyListItem(v.Id, v.Name, v.JobTitleId, v.JobTitle != null ? v.JobTitle.Title : null, v.HiringManagerId,
                v.HiringManager != null ? v.HiringManager.FirstName + " " + v.HiringManager.LastName : null, v.NumberOfPositions, v.Status,
                db.JobCandidateVacancies.Count(cv => cv.VacancyId == v.Id), v.DefinedTime))
            .ToListAsync(ct);
    }

    public Task<JobVacancy?> GetVacancyAsync(int id, CancellationToken ct = default) =>
        db.JobVacancies.AsNoTracking().Include(v => v.JobTitle).Include(v => v.HiringManager).FirstOrDefaultAsync(v => v.Id == id, ct);

    public async Task<JobVacancy> CreateVacancyAsync(JobVacancy vacancy, CancellationToken ct = default)
    {
        await ValidateVacancyAsync(vacancy, ct);
        var now = DateTime.Now;
        vacancy.Id = 0;
        vacancy.DefinedTime = now;
        vacancy.UpdatedTime = now;
        vacancy.JobTitle = null;
        vacancy.HiringManager = null;
        db.JobVacancies.Add(vacancy);
        await db.SaveChangesAsync(ct);
        return vacancy;
    }

    public async Task<JobVacancy> UpdateVacancyAsync(JobVacancy input, CancellationToken ct = default)
    {
        var v = await db.JobVacancies.FirstOrDefaultAsync(x => x.Id == input.Id, ct) ?? throw new BusinessRuleException("Vacancy tidak ditemukan.");
        await ValidateVacancyAsync(input, ct);
        v.Name = input.Name.Trim();
        v.JobTitleId = input.JobTitleId;
        v.HiringManagerId = input.HiringManagerId;
        v.Description = input.Description;
        v.NumberOfPositions = input.NumberOfPositions;
        v.Status = input.Status;
        v.PublishedInFeed = input.PublishedInFeed;
        v.UpdatedTime = DateTime.Now;
        await db.SaveChangesAsync(ct);
        return v;
    }

    private async Task ValidateVacancyAsync(JobVacancy v, CancellationToken ct)
    {
        v.Name = (v.Name ?? "").Trim();
        if (v.Name.Length == 0) throw new BusinessRuleException("Vacancy name wajib diisi.");
        if (v.Name.Length > 100) throw new BusinessRuleException("Vacancy name maksimal 100 karakter.");
        if (v.NumberOfPositions is < 1 or > 99) throw new BusinessRuleException("Number of positions harus 1–99.");
        if (!await db.JobTitles.AnyAsync(j => j.Id == v.JobTitleId && j.IsDeleted != true, ct))
            throw new BusinessRuleException("Job title tidak valid.");
        if (v.HiringManagerId.HasValue &&
            !await db.Employees.AnyAsync(e => e.EmpNumber == v.HiringManagerId && e.PurgedAt == null && e.TerminationId == null, ct))
            throw new BusinessRuleException("Hiring manager harus employee aktif.");
        if (await db.JobVacancies.AnyAsync(x => x.Name == v.Name && x.Id != v.Id, ct))
            throw new BusinessRuleException($"Vacancy '{v.Name}' sudah ada.");
    }

    public async Task SetVacancyActiveAsync(int id, bool active, CancellationToken ct = default)
    {
        var v = await db.JobVacancies.FirstOrDefaultAsync(x => x.Id == id, ct) ?? throw new BusinessRuleException("Vacancy tidak ditemukan.");
        v.Status = active;
        v.UpdatedTime = DateTime.Now;
        await db.SaveChangesAsync(ct);
    }

    public async Task<int> DeleteVacanciesAsync(IReadOnlyCollection<int> ids, CancellationToken ct = default)
    {
        if (await db.JobCandidateVacancies.AnyAsync(cv => ids.Contains(cv.VacancyId), ct))
            throw new BusinessRuleException("Vacancy yang masih memiliki kandidat tidak bisa dihapus. Tutup (Close) vacancy tersebut.");
        // riwayat lama tetap ada (nama vacancy tersimpan di candidate_vacancy_name)
        foreach (var h in await db.JobCandidateHistories.Where(h => h.VacancyId != null && ids.Contains(h.VacancyId.Value)).ToListAsync(ct))
            h.VacancyId = null;
        var list = await db.JobVacancies.Where(v => ids.Contains(v.Id)).ToListAsync(ct);
        db.JobVacancies.RemoveRange(list);
        await db.SaveChangesAsync(ct);
        return list.Count;
    }

    // ================================================================== Candidate

    public Task<List<JobCandidate>> GetCandidatesAsync(CancellationToken ct = default) =>
        db.JobCandidates.AsNoTracking().OrderByDescending(c => c.DateOfApplication).Take(500).ToListAsync(ct);

    private IQueryable<JobCandidate> Scoped(int? scopeEmpNumber)
    {
        var q = db.JobCandidates.AsNoTracking();
        if (scopeEmpNumber is int me)
            q = q.Where(c => c.AddedPerson == me
                || db.JobCandidateVacancies.Any(cv => cv.CandidateId == c.Id && db.JobVacancies.Any(v => v.Id == cv.VacancyId && v.HiringManagerId == me))
                || db.JobInterviews.Any(i => i.CandidateId == c.Id && db.JobInterviewInterviewers.Any(x => x.InterviewId == i.Id && x.InterviewerEmpNumber == me)));
        return q;
    }

    public async Task<List<CandidateListItem>> SearchCandidatesAsync(CandidateSearch s, int? scopeEmpNumber, CancellationToken ct = default)
    {
        var q = Scoped(scopeEmpNumber);
        if (s.VacancyId is int vid) q = q.Where(c => db.JobCandidateVacancies.Any(cv => cv.CandidateId == c.Id && cv.VacancyId == vid));
        if (s.JobTitleId is int jt)
            q = q.Where(c => db.JobCandidateVacancies.Any(cv => cv.CandidateId == c.Id && db.JobVacancies.Any(v => v.Id == cv.VacancyId && v.JobTitleId == jt)));
        if (s.HiringManagerId is int hm)
            q = q.Where(c => db.JobCandidateVacancies.Any(cv => cv.CandidateId == c.Id && db.JobVacancies.Any(v => v.Id == cv.VacancyId && v.HiringManagerId == hm)));
        if (!string.IsNullOrWhiteSpace(s.Status)) q = q.Where(c => db.JobCandidateVacancies.Any(cv => cv.CandidateId == c.Id && cv.Status == s.Status));
        if (!string.IsNullOrWhiteSpace(s.Name))
        {
            var n = s.Name.Trim();
            q = q.Where(c => (c.FirstName + " " + c.LastName).Contains(n) || c.Email.Contains(n));
        }
        if (!string.IsNullOrWhiteSpace(s.Keywords))
            foreach (var k in s.Keywords.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
                q = q.Where(c => c.Keywords != null && c.Keywords.Contains(k));
        if (s.From is DateTime from) q = q.Where(c => c.DateOfApplication >= from.Date);
        if (s.To is DateTime to) q = q.Where(c => c.DateOfApplication <= to.Date);
        if (s.ModeOfApplication is int mode) q = q.Where(c => c.ModeOfApplication == mode);

        var cands = await q.OrderByDescending(c => c.DateOfApplication).ThenByDescending(c => c.Id).Take(1000)
            .Select(c => new { c.Id, c.FirstName, c.MiddleName, c.LastName, c.Email, c.DateOfApplication }).ToListAsync(ct);
        var ids = cands.Select(r => r.Id).ToList();
        var apps = await db.JobCandidateVacancies.AsNoTracking().Where(cv => ids.Contains(cv.CandidateId)).ToListAsync(ct);
        var vids = apps.Select(a => a.VacancyId).Distinct().ToList();
        var vacancies = await db.JobVacancies.AsNoTracking().Where(v => vids.Contains(v.Id)).ToDictionaryAsync(v => v.Id, ct);
        var withResume = (await db.JobCandidateAttachments.AsNoTracking().Where(a => ids.Contains(a.CandidateId)).Select(a => a.CandidateId).ToListAsync(ct)).ToHashSet();
        var hmIds = vacancies.Values.Where(v => v.HiringManagerId != null).Select(v => v.HiringManagerId!.Value).Distinct().ToList();
        var hms = await db.Employees.AsNoTracking().Where(e => hmIds.Contains(e.EmpNumber)).ToDictionaryAsync(e => e.EmpNumber, e => e.FirstName + " " + e.LastName, ct);

        return cands.Select(r =>
        {
            var app = apps.FirstOrDefault(a => a.CandidateId == r.Id);
            var v = app is null ? null : vacancies.GetValueOrDefault(app.VacancyId);
            return new CandidateListItem(r.Id,
                string.Join(" ", new[] { r.FirstName, r.MiddleName, r.LastName }.Where(x => !string.IsNullOrWhiteSpace(x))),
                r.Email, v?.Id, v?.Name, v?.HiringManagerId is int h ? hms.GetValueOrDefault(h) : null, app?.Status,
                r.DateOfApplication, withResume.Contains(r.Id));
        }).ToList();
    }

    public Task<bool> CanAccessCandidateAsync(int candidateId, int? scopeEmpNumber, CancellationToken ct = default) =>
        Scoped(scopeEmpNumber).AnyAsync(c => c.Id == candidateId, ct);

    public async Task<CandidateDetail?> GetCandidateAsync(int id, CancellationToken ct = default)
    {
        var c = await db.JobCandidates.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id, ct);
        if (c is null) return null;
        var app = await db.JobCandidateVacancies.AsNoTracking().FirstOrDefaultAsync(x => x.CandidateId == id, ct);
        var vacancy = app is null ? null : await db.JobVacancies.AsNoTracking().Include(v => v.JobTitle).FirstOrDefaultAsync(v => v.Id == app.VacancyId, ct);
        var resume = await db.JobCandidateAttachments.AsNoTracking().Where(a => a.CandidateId == id)
            .Select(a => new ResumeInfo(a.Id, a.FileName, a.FileType, a.FileSize)).FirstOrDefaultAsync(ct);

        var interviews = await db.JobInterviews.AsNoTracking().Where(i => i.CandidateId == id).OrderBy(i => i.Date).ThenBy(i => i.Id).ToListAsync(ct);
        var interviewIds = interviews.Select(i => i.Id).ToList();
        var interviewers = await db.JobInterviewInterviewers.AsNoTracking().Where(x => interviewIds.Contains(x.InterviewId)).ToListAsync(ct);
        var history = await db.JobCandidateHistories.AsNoTracking().Where(h => h.CandidateId == id).OrderByDescending(h => h.PerformedDate).ThenByDescending(h => h.Id).ToListAsync(ct);

        var empIds = interviewers.Select(x => x.InterviewerEmpNumber)
            .Concat(history.Where(h => h.PerformedBy != null).Select(h => h.PerformedBy!.Value))
            .Concat(vacancy?.HiringManagerId is int hm ? new[] { hm } : Array.Empty<int>()).Distinct().ToList();
        var names = await db.Employees.AsNoTracking().Where(e => empIds.Contains(e.EmpNumber)).ToDictionaryAsync(e => e.EmpNumber, e => e.FirstName + " " + e.LastName, ct);

        return new CandidateDetail(c, app, vacancy, vacancy?.HiringManagerId is int h2 ? names.GetValueOrDefault(h2) : null, resume,
            interviews.Select(i =>
            {
                var who = interviewers.Where(x => x.InterviewId == i.Id).Select(x => x.InterviewerEmpNumber).ToList();
                return new InterviewInfo(i.Id, i.Name, i.Date, i.Time, i.Note, who, who.Select(e => names.GetValueOrDefault(e) ?? $"#{e}").ToList());
            }).ToList(),
            history.Select(h => new CandidateHistoryItem(h.Id, h.Action, RecruitmentAction.Label(h.Action), h.CandidateVacancyName,
                h.PerformedBy is int p ? names.GetValueOrDefault(p) : null, h.PerformedDate, h.Note, h.Interviewers)).ToList());
    }

    public async Task<JobCandidate> SaveCandidateAsync(int id, CandidateInput input, UploadedFile? resume, bool removeResume, int? performedBy, CancellationToken ct = default)
    {
        var first = Req(input.FirstName, "First name", 30);
        var last = Req(input.LastName, "Last name", 30);
        var email = Req(input.Email, "Email", 100);
        if (!System.Net.Mail.MailAddress.TryCreate(email, out _)) throw new BusinessRuleException("Format email tidak valid.");
        var middle = Opt(input.MiddleName, "Middle name", 30);
        var phone = Opt(input.ContactNumber, "Contact number", 30);
        var keywords = Opt(input.Keywords, "Keywords", 255);
        if (resume is not null) ValidateResume(resume);

        // validasi vacancy sebelum ada perubahan
        if (id != 0 && !await db.JobCandidates.AnyAsync(x => x.Id == id, ct)) throw new BusinessRuleException("Kandidat tidak ditemukan.");
        var current = id == 0 ? null : await db.JobCandidateVacancies.FirstOrDefaultAsync(x => x.CandidateId == id, ct);
        JobVacancy? newVacancy = null;
        if (input.VacancyId is int vid && vid != current?.VacancyId)
        {
            newVacancy = await db.JobVacancies.AsNoTracking().FirstOrDefaultAsync(v => v.Id == vid, ct) ?? throw new BusinessRuleException("Vacancy tidak ditemukan.");
            if (!newVacancy.Status) throw new BusinessRuleException("Vacancy sudah ditutup.");
        }
        if (current?.Status == RecruitmentStatus.Hired && input.VacancyId != current.VacancyId)
            throw new BusinessRuleException("Vacancy kandidat yang sudah HIRED tidak bisa diubah.");

        var now = DateTime.Now;
        JobCandidate c;
        if (id == 0)
        {
            c = new JobCandidate { ModeOfApplication = 1, Status = 1, AddedPerson = performedBy };
            db.JobCandidates.Add(c);
        }
        else
        {
            c = await db.JobCandidates.FirstOrDefaultAsync(x => x.Id == id, ct) ?? throw new BusinessRuleException("Kandidat tidak ditemukan.");
        }
        c.FirstName = first;
        c.MiddleName = middle;
        c.LastName = last;
        c.Email = email;
        c.ContactNumber = phone;
        c.Keywords = keywords;
        c.Comment = string.IsNullOrWhiteSpace(input.Comment) ? null : input.Comment.Trim();
        c.DateOfApplication = (input.DateOfApplication ?? DateTime.Today).Date;
        c.ConsentToKeepData = input.ConsentToKeepData;

        await db.SaveChangesAsync(ct);   // id kandidat baru
        if (id == 0) History(c.Id, RecruitmentAction.Added, null, null, performedBy, now);

        if (current is not null && input.VacancyId != current.VacancyId)
        {
            var oldName = await db.JobVacancies.Where(v => v.Id == current.VacancyId).Select(v => v.Name).FirstOrDefaultAsync(ct);
            foreach (var h in await db.JobCandidateHistories.Where(h => h.CandidateId == c.Id && h.VacancyId == current.VacancyId).ToListAsync(ct))
                h.VacancyId = null;
            var oldInterviews = await db.JobInterviews.Where(i => i.CandidateVacancyId == current.Id).ToListAsync(ct);
            foreach (var i in oldInterviews) i.CandidateVacancyId = null;
            db.JobCandidateVacancies.Remove(current);
            History(c.Id, RecruitmentAction.VacancyRemoved, null, oldName, performedBy, now);
        }
        if (newVacancy is not null)
        {
            db.JobCandidateVacancies.Add(new JobCandidateVacancy
            {
                CandidateId = c.Id, VacancyId = newVacancy.Id, Status = RecruitmentStatus.ApplicationInitiated, AppliedDate = c.DateOfApplication,
            });
            History(c.Id, RecruitmentAction.AttachVacancy, newVacancy.Id, newVacancy.Name, performedBy, now);
        }

        if (removeResume || resume is not null)
            db.JobCandidateAttachments.RemoveRange(await db.JobCandidateAttachments.Where(a => a.CandidateId == c.Id).ToListAsync(ct));
        if (resume is not null)
            db.JobCandidateAttachments.Add(new JobCandidateAttachment
            {
                CandidateId = c.Id, FileName = Path.GetFileName(resume.FileName), FileType = resume.ContentType,
                FileSize = resume.Content.Length, FileContent = resume.Content, AttachmentType = JobCandidateAttachment.TypeResume,
            });
        await db.SaveChangesAsync(ct);
        return c;
    }

    public static void ValidateResume(UploadedFile f)
    {
        if (f.Content.Length == 0) throw new BusinessRuleException("File resume kosong.");
        if (f.Content.Length > MaxResumeBytes) throw new BusinessRuleException("Ukuran resume maksimal 1 MB.");
        var ext = Path.GetExtension(f.FileName).ToLowerInvariant();
        if (!ResumeExtensions.Contains(ext)) throw new BusinessRuleException("Format resume harus " + string.Join(", ", ResumeExtensions) + ".");
        if (Path.GetFileName(f.FileName).Length > 200) throw new BusinessRuleException("Nama file terlalu panjang.");
    }

    public async Task<int> DeleteCandidatesAsync(IReadOnlyCollection<int> ids, CancellationToken ct = default)
    {
        var candidates = await db.JobCandidates.Where(c => ids.Contains(c.Id)).ToListAsync(ct);
        var cid = candidates.Select(c => c.Id).ToList();
        var interviews = await db.JobInterviews.Where(i => i.CandidateId != null && cid.Contains(i.CandidateId.Value)).ToListAsync(ct);
        var iid = interviews.Select(i => i.Id).ToList();
        db.JobInterviewInterviewers.RemoveRange(await db.JobInterviewInterviewers.Where(x => iid.Contains(x.InterviewId)).ToListAsync(ct));
        db.JobCandidateHistories.RemoveRange(await db.JobCandidateHistories.Where(h => cid.Contains(h.CandidateId)).ToListAsync(ct));
        db.JobInterviews.RemoveRange(interviews);
        db.JobCandidateVacancies.RemoveRange(await db.JobCandidateVacancies.Where(x => cid.Contains(x.CandidateId)).ToListAsync(ct));
        db.JobCandidateAttachments.RemoveRange(await db.JobCandidateAttachments.Where(x => cid.Contains(x.CandidateId)).ToListAsync(ct));
        db.JobCandidates.RemoveRange(candidates);
        await db.SaveChangesAsync(ct);
        return candidates.Count;
    }

    public Task<JobCandidateAttachment?> GetResumeAsync(int candidateId, CancellationToken ct = default) =>
        db.JobCandidateAttachments.AsNoTracking().FirstOrDefaultAsync(a => a.CandidateId == candidateId, ct);

    // ================================================================== Workflow

    public async Task<List<string>> GetWorkflowRolesAsync(int candidateId, int? empNumber, bool isAdmin, CancellationToken ct = default)
    {
        var roles = new List<string>();
        if (isAdmin) roles.Add(RecruitmentRole.Admin);
        if (empNumber is int me)
        {
            if (await db.JobCandidateVacancies.AnyAsync(cv => cv.CandidateId == candidateId
                    && db.JobVacancies.Any(v => v.Id == cv.VacancyId && v.HiringManagerId == me), ct))
                roles.Add(RecruitmentRole.HiringManager);
            // Interviewer hanya untuk interview terakhir kandidat
            var last = await db.JobInterviews.Where(i => i.CandidateId == candidateId).OrderByDescending(i => i.Id).Select(i => (int?)i.Id).FirstOrDefaultAsync(ct);
            if (last is int li && await db.JobInterviewInterviewers.AnyAsync(x => x.InterviewId == li && x.InterviewerEmpNumber == me, ct))
                roles.Add(RecruitmentRole.Interviewer);
        }
        return roles;
    }

    public async Task<List<int>> GetAllowedActionsAsync(int candidateId, IReadOnlyCollection<string> roles, CancellationToken ct = default)
    {
        var app = await db.JobCandidateVacancies.AsNoTracking().FirstOrDefaultAsync(x => x.CandidateId == candidateId, ct);
        if (app is null || roles.Count == 0) return new();
        if (!await db.JobVacancies.AnyAsync(v => v.Id == app.VacancyId && v.Status, ct)) return new();   // vacancy ditutup
        var actions = await db.WorkflowStateMachines.AsNoTracking()
            .Where(w => w.Workflow == WorkflowStateMachine.FlowRecruitment && w.State == app.Status && roles.Contains(w.Role))
            .Select(w => w.Action).Distinct().ToListAsync(ct);
        return actions.Select(a => int.TryParse(a, out var n) ? n : 0).Where(n => n > 0).OrderBy(n => n).ToList();
    }

    public async Task<int?> PerformActionAsync(int candidateId, int action, string? note, int? performedBy, IReadOnlyCollection<string> roles,
        InterviewInput? interview = null, CancellationToken ct = default)
    {
        if (!(await GetAllowedActionsAsync(candidateId, roles, ct)).Contains(action))
            throw new BusinessRuleException("Aksi tidak diizinkan untuk status kandidat saat ini.");
        var app = await db.JobCandidateVacancies.FirstAsync(x => x.CandidateId == candidateId, ct);
        var vacancy = await db.JobVacancies.AsNoTracking().FirstAsync(v => v.Id == app.VacancyId, ct);
        var candidate = await db.JobCandidates.FirstAsync(c => c.Id == candidateId, ct);
        var now = DateTime.Now;
        var history = History(candidateId, action, vacancy.Id, vacancy.Name, performedBy, now);
        history.Note = string.IsNullOrWhiteSpace(note) ? null : note.Trim();

        int? newEmp = null;
        switch (action)
        {
            case RecruitmentAction.ScheduleInterview:
            {
                if (interview is null) throw new BusinessRuleException("Data interview wajib diisi.");
                var name = Req(interview.Name, "Interview title", 100);
                if (interview.Date is null) throw new BusinessRuleException("Tanggal interview wajib diisi.");
                var who = interview.InterviewerEmpNumbers.Distinct().ToList();
                if (who.Count == 0) throw new BusinessRuleException("Minimal satu interviewer.");
                if (who.Count > 5) throw new BusinessRuleException("Maksimal 5 interviewer.");
                var people = await db.Employees.AsNoTracking().Where(e => who.Contains(e.EmpNumber) && e.PurgedAt == null && e.TerminationId == null)
                    .Select(e => new { e.EmpNumber, Name = e.FirstName + " " + e.LastName }).ToListAsync(ct);
                if (people.Count != who.Count) throw new BusinessRuleException("Interviewer harus employee aktif.");

                var i = new JobInterview { CandidateId = candidateId, CandidateVacancyId = app.Id, Name = name, Date = interview.Date.Value.Date, Time = interview.Time, Note = history.Note };
                db.JobInterviews.Add(i);
                await db.SaveChangesAsync(ct);
                foreach (var e in who) db.JobInterviewInterviewers.Add(new JobInterviewInterviewer { InterviewId = i.Id, InterviewerEmpNumber = e });
                history.InterviewId = i.Id;
                history.Interviewers = Trunc(string.Join(", ", people.Select(p => p.Name)), 255);
                break;
            }
            case RecruitmentAction.MarkPassed or RecruitmentAction.MarkFailed:
                history.InterviewId = await db.JobInterviews.Where(i => i.CandidateId == candidateId).OrderByDescending(i => i.Id).Select(i => (int?)i.Id).FirstOrDefaultAsync(ct);
                break;
            case RecruitmentAction.Hire:
            {
                var emp = await new EmployeeService(db).CreateAsync(new Employee
                {
                    FirstName = candidate.FirstName, MiddleName = candidate.MiddleName ?? string.Empty, LastName = candidate.LastName,
                    OtherEmail = candidate.Email, JobTitleId = vacancy.JobTitleId,
                }, ct);
                newEmp = emp.EmpNumber;
                history.Note = Trunc($"{history.Note} [Employee Id {emp.EmployeeId}]".Trim(), 4000);
                break;
            }
        }

        app.Status = RecruitmentAction.ResultingStatus(action);
        await db.SaveChangesAsync(ct);
        if (notify is not null && action == RecruitmentAction.ScheduleInterview && history.InterviewId is int iid)
            await notify.InterviewScheduledAsync(iid, ct);
        return newEmp;
    }

    // ================================================================== helpers

    private JobCandidateHistory History(int candidateId, int action, int? vacancyId, string? vacancyName, int? performedBy, DateTime when)
    {
        var h = new JobCandidateHistory
        {
            CandidateId = candidateId, Action = action, VacancyId = vacancyId, CandidateVacancyName = vacancyName,
            PerformedBy = performedBy, PerformedDate = when,
        };
        db.JobCandidateHistories.Add(h);
        return h;
    }

    private static string Req(string? v, string label, int max)
    {
        var s = (v ?? "").Trim();
        if (s.Length == 0) throw new BusinessRuleException($"{label} wajib diisi.");
        if (s.Length > max) throw new BusinessRuleException($"{label} maksimal {max} karakter.");
        return s;
    }

    private static string? Opt(string? v, string label, int max)
    {
        if (string.IsNullOrWhiteSpace(v)) return null;
        var s = v.Trim();
        if (s.Length > max) throw new BusinessRuleException($"{label} maksimal {max} karakter.");
        return s;
    }

    private static string Trunc(string s, int max) => s.Length > max ? s[..max] : s;
}
