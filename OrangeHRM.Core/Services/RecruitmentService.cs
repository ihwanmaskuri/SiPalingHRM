using Microsoft.EntityFrameworkCore;
using OrangeHRM.Data;
using OrangeHRM.Entities;

namespace OrangeHRM.Core.Services;

public interface IRecruitmentService
{
    Task<List<JobVacancy>> GetVacanciesAsync(bool activeOnly = false, CancellationToken ct = default);
    Task<JobVacancy> CreateVacancyAsync(JobVacancy vacancy, CancellationToken ct = default);
    Task<List<JobCandidate>> GetCandidatesAsync(CancellationToken ct = default);
}

public class RecruitmentService(OrangeHRMContext db) : IRecruitmentService
{
    public Task<List<JobVacancy>> GetVacanciesAsync(bool activeOnly = false, CancellationToken ct = default)
    {
        var q = db.JobVacancies.AsNoTracking()
            .Include(v => v.JobTitle)
            .Include(v => v.HiringManager)
            .AsQueryable();
        if (activeOnly) q = q.Where(v => v.Status);
        return q.OrderByDescending(v => v.DefinedTime).ToListAsync(ct);
    }

    public async Task<JobVacancy> CreateVacancyAsync(JobVacancy vacancy, CancellationToken ct = default)
    {
        if (!await db.JobTitles.AnyAsync(j => j.Id == vacancy.JobTitleId && j.IsDeleted != true, ct))
            throw new BusinessRuleException("Job title tidak valid.");
        if (vacancy.HiringManagerId.HasValue &&
            !await db.Employees.AnyAsync(e => e.EmpNumber == vacancy.HiringManagerId && e.PurgedAt == null, ct))
            throw new BusinessRuleException("Hiring manager tidak ditemukan.");
        if (await db.JobVacancies.AnyAsync(v => v.Name == vacancy.Name, ct))
            throw new BusinessRuleException($"Vacancy '{vacancy.Name}' sudah ada.");

        var now = DateTime.Now;
        vacancy.Id = 0;
        vacancy.DefinedTime = now;
        vacancy.UpdatedTime = now;
        db.JobVacancies.Add(vacancy);
        await db.SaveChangesAsync(ct);
        return vacancy;
    }

    public Task<List<JobCandidate>> GetCandidatesAsync(CancellationToken ct = default) =>
        db.JobCandidates.AsNoTracking().OrderByDescending(c => c.DateOfApplication).Take(500).ToListAsync(ct);
}
