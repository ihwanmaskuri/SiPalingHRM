using Microsoft.EntityFrameworkCore;
using OrangeHRM.Core.Models;
using OrangeHRM.Data;
using OrangeHRM.Entities;

namespace OrangeHRM.Core.Services;

public interface IPerformanceService
{
    Task<List<Kpi>> GetKpisByJobTitleAsync(int jobTitleId, CancellationToken ct = default);
    /// <param name="empNumbers">null = semua employee (Admin).</param>
    Task<List<PerformanceReview>> GetReviewsAsync(IReadOnlyCollection<int>? empNumbers = null, CancellationToken ct = default);
    Task<PerformanceReview> CreateReviewAsync(PerformanceReviewInput input, CancellationToken ct = default);
}

public class PerformanceService(OrangeHRMContext db) : IPerformanceService
{
    public Task<List<Kpi>> GetKpisByJobTitleAsync(int jobTitleId, CancellationToken ct = default) =>
        db.Kpis.AsNoTracking()
            .Where(k => k.JobTitleId == jobTitleId && k.DeletedAt == null)
            .OrderBy(k => k.Indicators)
            .ToListAsync(ct);

    public Task<List<PerformanceReview>> GetReviewsAsync(IReadOnlyCollection<int>? empNumbers = null, CancellationToken ct = default)
    {
        var q = db.PerformanceReviews.AsNoTracking()
            .Include(r => r.Employee)
            .Include(r => r.JobTitle)
            .AsQueryable();
        if (empNumbers is not null) q = q.Where(r => r.EmpNumber != null && empNumbers.Contains(r.EmpNumber.Value));
        return q.OrderByDescending(r => r.DueDate).ThenByDescending(r => r.Id).ToListAsync(ct);
    }

    /// <summary>Review baru berstatus Inactive; job title &amp; sub unit diambil dari data employee saat ini.</summary>
    public async Task<PerformanceReview> CreateReviewAsync(PerformanceReviewInput input, CancellationToken ct = default)
    {
        if (input.WorkPeriodEnd < input.WorkPeriodStart)
            throw new BusinessRuleException("Review Period End harus setelah Review Period Start.");
        if (input.DueDate < input.WorkPeriodStart)
            throw new BusinessRuleException("Due Date tidak boleh sebelum Review Period Start.");

        var emp = await db.Employees.AsNoTracking()
            .FirstOrDefaultAsync(e => e.EmpNumber == input.EmpNumber && e.PurgedAt == null, ct)
            ?? throw new BusinessRuleException("Employee tidak ditemukan.");
        if (emp.JobTitleId is null)
            throw new BusinessRuleException("Employee belum memiliki Job Title (dibutuhkan untuk KPI).");

        var review = new PerformanceReview
        {
            EmpNumber = emp.EmpNumber,
            JobTitleId = emp.JobTitleId,
            DepartmentId = emp.SubunitId,
            WorkPeriodStart = input.WorkPeriodStart?.Date,
            WorkPeriodEnd = input.WorkPeriodEnd?.Date,
            DueDate = input.DueDate?.Date,
            StatusId = PerformanceReviewStatus.Inactive,
        };
        db.PerformanceReviews.Add(review);
        await db.SaveChangesAsync(ct);
        return review;
    }
}
