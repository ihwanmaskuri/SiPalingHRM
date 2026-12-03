using Microsoft.EntityFrameworkCore;
using OrangeHRM.Core.Models;
using OrangeHRM.Data;
using OrangeHRM.Entities;

namespace OrangeHRM.Core.Services;

public record KpiListItem(long Id, string Indicator, int JobTitleId, string JobTitle, int? MinRating, int? MaxRating, bool IsDefault);

public class ReviewSearch
{
    public int? EmpNumber { get; set; }
    public int? JobTitleId { get; set; }
    public int? SubunitId { get; set; }
    public int? StatusId { get; set; }
    public DateTime? From { get; set; }
    public DateTime? To { get; set; }
    public bool IncludePast { get; set; }
}

public record ReviewListItem(int Id, int EmpNumber, string EmployeeName, bool PastEmployee, string? JobTitle, string? Subunit,
    int? SupervisorEmpNumber, string? SupervisorName, DateTime? PeriodStart, DateTime? PeriodEnd, DateTime? DueDate,
    int StatusId, decimal? FinalRate, int? SelfStatus)
{
    public string Status => PerformanceReviewStatus.Name(StatusId);
}

public record KpiRating(int KpiId, string Indicator, int? MinRating, int? MaxRating, decimal? Rating, string? Comment);
public record ReviewerEvaluation(int ReviewerId, int? EmpNumber, string? Name, int Status, string? Comment, DateTime? CompletedDate,
    IReadOnlyList<KpiRating> Ratings)
{
    public bool IsCompleted => Status == Reviewer.StatusCompleted;
}

public record ReviewDetail(ReviewListItem Review, ReviewerEvaluation Self, ReviewerEvaluation Supervisor,
    string? FinalComment, decimal? FinalRate, DateTime? CompletedDate)
{
    public bool IsOpen => Review.StatusId is PerformanceReviewStatus.Activated or PerformanceReviewStatus.InProgress;
}

public record RatingInput(int KpiId, decimal? Rating, string? Comment);

public interface IPerformanceService
{
    // ---- KPI ----
    Task<List<KpiListItem>> GetKpisAsync(int? jobTitleId = null, CancellationToken ct = default);
    Task<List<Kpi>> GetKpisByJobTitleAsync(int jobTitleId, CancellationToken ct = default);
    Task<Kpi?> GetKpiAsync(long id, CancellationToken ct = default);
    /// <summary>KPI default (min/max dipakai sebagai nilai awal form KPI baru).</summary>
    Task<Kpi?> GetDefaultKpiAsync(CancellationToken ct = default);
    Task<Kpi> SaveKpiAsync(long id, int jobTitleId, string indicator, int minRating, int maxRating, bool isDefault, CancellationToken ct = default);
    Task<int> DeleteKpisAsync(IReadOnlyCollection<long> ids, CancellationToken ct = default);

    // ---- Review ----
    /// <param name="empNumbers">null = semua employee (Admin).</param>
    Task<List<PerformanceReview>> GetReviewsAsync(IReadOnlyCollection<int>? empNumbers = null, CancellationToken ct = default);
    /// <param name="scope">null = semua.</param>
    /// <param name="supervisorReviewer">Bila diisi: hanya review dengan supervisor reviewer ini.</param>
    /// <param name="hideInactive">true untuk tampilan ESS (review Inactive belum boleh dilihat employee).</param>
    Task<List<ReviewListItem>> SearchReviewsAsync(ReviewSearch search, IReadOnlyCollection<int>? scope, int? supervisorReviewer, bool hideInactive, CancellationToken ct = default);
    Task<PerformanceReview> CreateReviewAsync(PerformanceReviewInput input, CancellationToken ct = default);
    Task<PerformanceReview> CreateReviewAsync(PerformanceReviewInput input, bool activate, CancellationToken ct = default);
    /// <summary>Ubah review yang masih Inactive (opsional langsung Activate).</summary>
    Task<PerformanceReview> UpdateReviewAsync(int id, PerformanceReviewInput input, bool activate, CancellationToken ct = default);
    Task<int> DeleteReviewsAsync(IReadOnlyCollection<int> ids, CancellationToken ct = default);
    Task<ReviewDetail?> GetReviewAsync(int id, CancellationToken ct = default);
    /// <summary>Simpan penilaian self (Reviewer.GroupEmployee) atau supervisor (Reviewer.GroupSupervisor).</summary>
    Task SaveEvaluationAsync(int reviewId, int group, IReadOnlyList<RatingInput> ratings, string? comment, bool complete, CancellationToken ct = default);
    /// <summary>Final evaluation oleh supervisor/admin. complete = true menutup review (status Completed).</summary>
    Task FinalizeAsync(int reviewId, string? finalComment, decimal? finalRate, DateTime? completedDate, bool complete, CancellationToken ct = default);
    /// <summary>Supervisor aktif seorang employee (calon supervisor reviewer).</summary>
    Task<List<EmployeeOption>> GetSupervisorsAsync(int empNumber, CancellationToken ct = default);
}

public record EmployeeOption(int EmpNumber, string Name);

public class PerformanceService(OrangeHRMContext db) : IPerformanceService
{
    // ================================================================== KPI

    public async Task<List<KpiListItem>> GetKpisAsync(int? jobTitleId = null, CancellationToken ct = default)
    {
        var q = db.Kpis.AsNoTracking().Where(k => k.DeletedAt == null);
        if (jobTitleId is int jt) q = q.Where(k => k.JobTitleId == jt);
        return await q.OrderBy(k => k.JobTitle!.Title).ThenBy(k => k.Indicators)
            .Select(k => new KpiListItem(k.Id, k.Indicators ?? "", k.JobTitleId, k.JobTitle != null ? k.JobTitle.Title : "", k.MinRating, k.MaxRating, k.DefaultKpi == 1))
            .ToListAsync(ct);
    }

    public Task<List<Kpi>> GetKpisByJobTitleAsync(int jobTitleId, CancellationToken ct = default) =>
        db.Kpis.AsNoTracking()
            .Where(k => k.JobTitleId == jobTitleId && k.DeletedAt == null)
            .OrderBy(k => k.Indicators)
            .ToListAsync(ct);

    public Task<Kpi?> GetKpiAsync(long id, CancellationToken ct = default) =>
        db.Kpis.AsNoTracking().FirstOrDefaultAsync(k => k.Id == id && k.DeletedAt == null, ct);

    public Task<Kpi?> GetDefaultKpiAsync(CancellationToken ct = default) =>
        db.Kpis.AsNoTracking().FirstOrDefaultAsync(k => k.DefaultKpi == 1 && k.DeletedAt == null, ct);

    public async Task<Kpi> SaveKpiAsync(long id, int jobTitleId, string indicator, int minRating, int maxRating, bool isDefault, CancellationToken ct = default)
    {
        indicator = (indicator ?? "").Trim();
        if (indicator.Length == 0) throw new BusinessRuleException("Key Performance Indicator wajib diisi.");
        if (indicator.Length > 100) throw new BusinessRuleException("Key Performance Indicator maksimal 100 karakter.");
        if (minRating < 0 || maxRating > 100) throw new BusinessRuleException("Rating harus antara 0 dan 100.");
        if (minRating >= maxRating) throw new BusinessRuleException("Minimum Rating harus lebih kecil dari Maximum Rating.");
        if (!await db.JobTitles.AnyAsync(j => j.Id == jobTitleId && j.IsDeleted != true, ct)) throw new BusinessRuleException("Job Title tidak valid.");

        Kpi kpi;
        if (id == 0)
        {
            kpi = new Kpi();
            db.Kpis.Add(kpi);
        }
        else
        {
            kpi = await db.Kpis.FirstOrDefaultAsync(k => k.Id == id && k.DeletedAt == null, ct) ?? throw new BusinessRuleException("KPI tidak ditemukan.");
        }
        kpi.JobTitleId = jobTitleId;
        kpi.Indicators = indicator;
        kpi.MinRating = minRating;
        kpi.MaxRating = maxRating;
        kpi.DefaultKpi = isDefault ? (short)1 : null;
        if (isDefault)
            foreach (var other in await db.Kpis.Where(k => k.DefaultKpi == 1 && k.Id != id).ToListAsync(ct))
                if (!ReferenceEquals(other, kpi)) other.DefaultKpi = null;
        await db.SaveChangesAsync(ct);
        return kpi;
    }

    /// <summary>Soft delete (deleted_at) agar rating di review lama tetap utuh.</summary>
    public async Task<int> DeleteKpisAsync(IReadOnlyCollection<long> ids, CancellationToken ct = default)
    {
        var list = await db.Kpis.Where(k => ids.Contains(k.Id) && k.DeletedAt == null).ToListAsync(ct);
        foreach (var k in list) { k.DeletedAt = DateTime.Now; k.DefaultKpi = null; }
        await db.SaveChangesAsync(ct);
        return list.Count;
    }

    // ================================================================== Review list

    public Task<List<PerformanceReview>> GetReviewsAsync(IReadOnlyCollection<int>? empNumbers = null, CancellationToken ct = default)
    {
        var q = db.PerformanceReviews.AsNoTracking()
            .Include(r => r.Employee)
            .Include(r => r.JobTitle)
            .AsQueryable();
        if (empNumbers is not null) q = q.Where(r => r.EmpNumber != null && empNumbers.Contains(r.EmpNumber.Value));
        return q.OrderByDescending(r => r.DueDate).ThenByDescending(r => r.Id).ToListAsync(ct);
    }

    public async Task<List<ReviewListItem>> SearchReviewsAsync(ReviewSearch s, IReadOnlyCollection<int>? scope, int? supervisorReviewer, bool hideInactive,
        CancellationToken ct = default)
    {
        var q = db.PerformanceReviews.AsNoTracking().AsQueryable();
        if (scope is not null) q = q.Where(r => r.EmpNumber != null && scope.Contains(r.EmpNumber.Value));
        if (supervisorReviewer is int sup)
            q = q.Where(r => db.Reviewers.Any(v => v.ReviewId == r.Id && v.GroupId == Reviewer.GroupSupervisor && v.EmpNumber == sup));
        if (hideInactive) q = q.Where(r => r.StatusId != PerformanceReviewStatus.Inactive);
        if (s.EmpNumber is int emp) q = q.Where(r => r.EmpNumber == emp);
        if (s.JobTitleId is int jt) q = q.Where(r => r.JobTitleId == jt);
        if (s.SubunitId is int su) q = q.Where(r => r.DepartmentId == su);
        if (s.StatusId is int st) q = q.Where(r => r.StatusId == st);
        if (s.From is DateTime from) q = q.Where(r => r.WorkPeriodEnd >= from.Date);
        if (s.To is DateTime to) q = q.Where(r => r.WorkPeriodStart <= to.Date);
        if (!s.IncludePast) q = q.Where(r => r.Employee!.TerminationId == null);

        var ids = await q.OrderByDescending(r => r.DueDate).ThenByDescending(r => r.Id).Select(r => r.Id).Take(1000).ToListAsync(ct);
        return await ListItemsAsync(ids, ct);
    }

    private async Task<List<ReviewListItem>> ListItemsAsync(IReadOnlyList<int> ids, CancellationToken ct)
    {
        var reviews = await db.PerformanceReviews.AsNoTracking().Where(r => ids.Contains(r.Id))
            .Select(r => new
            {
                r.Id, r.EmpNumber, r.WorkPeriodStart, r.WorkPeriodEnd, r.DueDate, r.StatusId, r.FinalRate,
                Name = r.Employee != null ? r.Employee.FirstName + " " + r.Employee.LastName : null,
                Past = r.Employee != null && r.Employee.TerminationId != null,
                JobTitle = r.JobTitle != null ? r.JobTitle.Title : null,
                r.DepartmentId,
            }).ToListAsync(ct);
        var reviewers = await db.Reviewers.AsNoTracking().Where(v => v.ReviewId != null && ids.Contains(v.ReviewId.Value)).ToListAsync(ct);
        var supIds = reviewers.Where(v => v.GroupId == Reviewer.GroupSupervisor && v.EmpNumber != null).Select(v => v.EmpNumber!.Value).Distinct().ToList();
        var supNames = await db.Employees.AsNoTracking().Where(e => supIds.Contains(e.EmpNumber))
            .ToDictionaryAsync(e => e.EmpNumber, e => e.FirstName + " " + e.LastName, ct);
        var subIds = reviews.Where(r => r.DepartmentId != null).Select(r => r.DepartmentId!.Value).Distinct().ToList();
        var subunits = await db.Subunits.AsNoTracking().Where(u => subIds.Contains(u.Id)).ToDictionaryAsync(u => u.Id, u => u.Name, ct);

        var order = ids.Select((id, i) => (id, i)).ToDictionary(x => x.id, x => x.i);
        return reviews.OrderBy(r => order[r.Id]).Select(r =>
        {
            var sup = reviewers.FirstOrDefault(v => v.ReviewId == r.Id && v.GroupId == Reviewer.GroupSupervisor);
            var self = reviewers.FirstOrDefault(v => v.ReviewId == r.Id && v.GroupId == Reviewer.GroupEmployee);
            return new ReviewListItem(r.Id, r.EmpNumber ?? 0, r.Name ?? $"#{r.EmpNumber}", r.Past, r.JobTitle,
                r.DepartmentId is int d ? subunits.GetValueOrDefault(d) : null,
                sup?.EmpNumber, sup?.EmpNumber is int se ? supNames.GetValueOrDefault(se) : null,
                r.WorkPeriodStart, r.WorkPeriodEnd, r.DueDate, r.StatusId ?? PerformanceReviewStatus.Inactive, r.FinalRate, self?.Status);
        }).ToList();
    }

    // ================================================================== Review create/update/delete

    public Task<PerformanceReview> CreateReviewAsync(PerformanceReviewInput input, CancellationToken ct = default) =>
        CreateReviewAsync(input, activate: false, ct);

    public async Task<PerformanceReview> CreateReviewAsync(PerformanceReviewInput input, bool activate, CancellationToken ct = default)
    {
        var review = new PerformanceReview { StatusId = PerformanceReviewStatus.Inactive };
        await ApplyAsync(review, input, activate, ct);
        db.PerformanceReviews.Add(review);
        await db.SaveChangesAsync(ct);
        await SetReviewersAsync(review, input, ct);
        return review;
    }

    public async Task<PerformanceReview> UpdateReviewAsync(int id, PerformanceReviewInput input, bool activate, CancellationToken ct = default)
    {
        var review = await db.PerformanceReviews.FirstOrDefaultAsync(r => r.Id == id, ct) ?? throw new BusinessRuleException("Review tidak ditemukan.");
        if (review.StatusId != PerformanceReviewStatus.Inactive) throw new BusinessRuleException("Hanya review berstatus Inactive yang bisa diubah.");
        await ApplyAsync(review, input, activate, ct);
        db.Reviewers.RemoveRange(await db.Reviewers.Where(v => v.ReviewId == id).ToListAsync(ct));
        await db.SaveChangesAsync(ct);
        await SetReviewersAsync(review, input, ct);
        return review;
    }

    /// <summary>Validasi + isi field. Job title &amp; sub unit diambil dari data employee saat ini (seperti OrangeHRM).</summary>
    private async Task ApplyAsync(PerformanceReview review, PerformanceReviewInput input, bool activate, CancellationToken ct)
    {
        if (input.WorkPeriodStart is null || input.WorkPeriodEnd is null || input.DueDate is null)
            throw new BusinessRuleException("Review period dan due date wajib diisi.");
        if (input.WorkPeriodEnd < input.WorkPeriodStart)
            throw new BusinessRuleException("Review Period End harus setelah Review Period Start.");
        if (input.DueDate < input.WorkPeriodStart)
            throw new BusinessRuleException("Due Date tidak boleh sebelum Review Period Start.");

        var emp = await db.Employees.AsNoTracking()
            .FirstOrDefaultAsync(e => e.EmpNumber == input.EmpNumber && e.PurgedAt == null, ct)
            ?? throw new BusinessRuleException("Employee tidak ditemukan.");
        if (emp.TerminationId != null) throw new BusinessRuleException("Employee sudah tidak aktif.");
        if (emp.JobTitleId is null)
            throw new BusinessRuleException("Employee belum memiliki Job Title (dibutuhkan untuk KPI).");

        if (input.SupervisorEmpNumber is not int sup) throw new BusinessRuleException("Supervisor reviewer wajib diisi.");
        if (sup == emp.EmpNumber) throw new BusinessRuleException("Employee tidak bisa menjadi reviewer untuk dirinya sendiri.");
        if (!await db.EmpReportTos.AnyAsync(r => r.SupervisorEmpNumber == sup && r.SubordinateEmpNumber == emp.EmpNumber, ct))
            throw new BusinessRuleException("Reviewer harus supervisor employee tersebut (lihat PIM → Report-to).");
        if (!await db.Employees.AnyAsync(e => e.EmpNumber == sup && e.TerminationId == null && e.PurgedAt == null, ct))
            throw new BusinessRuleException("Supervisor reviewer sudah tidak aktif.");

        if (activate && !await db.Kpis.AnyAsync(k => k.JobTitleId == emp.JobTitleId && k.DeletedAt == null, ct))
            throw new BusinessRuleException("Belum ada KPI untuk job title employee ini. Tambahkan KPI terlebih dahulu.");

        review.EmpNumber = emp.EmpNumber;
        review.JobTitleId = emp.JobTitleId;
        review.DepartmentId = emp.SubunitId;
        review.WorkPeriodStart = input.WorkPeriodStart.Value.Date;
        review.WorkPeriodEnd = input.WorkPeriodEnd.Value.Date;
        review.DueDate = input.DueDate.Value.Date;
        if (activate)
        {
            review.StatusId = PerformanceReviewStatus.Activated;
            review.ActivatedDate = DateTime.Now;
        }
    }

    /// <summary>Reviewer supervisor + self; bila review aktif, baris rating kosong dibuat untuk setiap KPI.</summary>
    private async Task SetReviewersAsync(PerformanceReview review, PerformanceReviewInput input, CancellationToken ct)
    {
        var sup = new Reviewer { ReviewId = review.Id, EmpNumber = input.SupervisorEmpNumber, GroupId = Reviewer.GroupSupervisor, Status = Reviewer.StatusActivated };
        var self = new Reviewer { ReviewId = review.Id, EmpNumber = review.EmpNumber, GroupId = Reviewer.GroupEmployee, Status = Reviewer.StatusActivated };
        db.Reviewers.AddRange(sup, self);
        await db.SaveChangesAsync(ct);
        if (review.StatusId == PerformanceReviewStatus.Activated) await CreateRatingRowsAsync(review, ct);
    }

    private async Task CreateRatingRowsAsync(PerformanceReview review, CancellationToken ct)
    {
        var kpis = await db.Kpis.Where(k => k.JobTitleId == review.JobTitleId && k.DeletedAt == null).Select(k => k.Id).ToListAsync(ct);
        var reviewers = await db.Reviewers.Where(v => v.ReviewId == review.Id).ToListAsync(ct);
        foreach (var v in reviewers)
            foreach (var k in kpis)
                db.ReviewerRatings.Add(new ReviewerRating { ReviewId = review.Id, ReviewerId = v.Id, KpiId = (int)k });
        await db.SaveChangesAsync(ct);
    }

    public async Task<int> DeleteReviewsAsync(IReadOnlyCollection<int> ids, CancellationToken ct = default)
    {
        var reviews = await db.PerformanceReviews.Where(r => ids.Contains(r.Id)).ToListAsync(ct);
        var rid = reviews.Select(r => (int?)r.Id).ToList();
        db.ReviewerRatings.RemoveRange(await db.ReviewerRatings.Where(x => rid.Contains(x.ReviewId)).ToListAsync(ct));
        db.Reviewers.RemoveRange(await db.Reviewers.Where(x => rid.Contains(x.ReviewId)).ToListAsync(ct));
        db.PerformanceReviews.RemoveRange(reviews);
        await db.SaveChangesAsync(ct);
        return reviews.Count;
    }

    // ================================================================== Evaluation

    public async Task<ReviewDetail?> GetReviewAsync(int id, CancellationToken ct = default)
    {
        var review = await db.PerformanceReviews.AsNoTracking().FirstOrDefaultAsync(r => r.Id == id, ct);
        if (review is null) return null;
        var item = (await ListItemsAsync(new[] { id }, ct)).Single();
        var reviewers = await db.Reviewers.AsNoTracking().Where(v => v.ReviewId == id).ToListAsync(ct);
        var ratings = await db.ReviewerRatings.AsNoTracking().Where(x => x.ReviewId == id).ToListAsync(ct);

        // KPI: yang sudah punya baris rating (review aktif), atau KPI job title saat ini (review Inactive)
        var kpiIds = ratings.Where(x => x.KpiId != null).Select(x => (long)x.KpiId!.Value).Distinct().ToList();
        var kpis = kpiIds.Count > 0
            ? await db.Kpis.AsNoTracking().Where(k => kpiIds.Contains(k.Id)).ToListAsync(ct)
            : await db.Kpis.AsNoTracking().Where(k => k.JobTitleId == review.JobTitleId && k.DeletedAt == null).ToListAsync(ct);
        kpis = kpis.OrderBy(k => k.Indicators).ToList();
        var names = await db.Employees.AsNoTracking().Where(e => reviewers.Select(v => v.EmpNumber).Contains(e.EmpNumber))
            .ToDictionaryAsync(e => e.EmpNumber, e => e.FirstName + " " + e.LastName, ct);

        ReviewerEvaluation Eval(int group)
        {
            var v = reviewers.FirstOrDefault(x => x.GroupId == group);
            var mine = ratings.Where(x => v != null && x.ReviewerId == v.Id).ToList();
            return new ReviewerEvaluation(v?.Id ?? 0, v?.EmpNumber, v?.EmpNumber is int e ? names.GetValueOrDefault(e) : null,
                v?.Status ?? Reviewer.StatusActivated, v?.Comment, v?.CompletedDate,
                kpis.Select(k =>
                {
                    var r = mine.FirstOrDefault(x => x.KpiId == k.Id);
                    return new KpiRating((int)k.Id, k.Indicators ?? "", k.MinRating, k.MaxRating, r?.Rating, r?.Comment);
                }).ToList());
        }

        return new ReviewDetail(item, Eval(Reviewer.GroupEmployee), Eval(Reviewer.GroupSupervisor), review.FinalComment, review.FinalRate, review.CompletedDate);
    }

    public async Task SaveEvaluationAsync(int reviewId, int group, IReadOnlyList<RatingInput> ratings, string? comment, bool complete, CancellationToken ct = default)
    {
        var review = await db.PerformanceReviews.FirstOrDefaultAsync(r => r.Id == reviewId, ct) ?? throw new BusinessRuleException("Review tidak ditemukan.");
        if (review.StatusId is not (PerformanceReviewStatus.Activated or PerformanceReviewStatus.InProgress))
            throw new BusinessRuleException("Review tidak dalam status yang bisa dinilai.");
        var reviewer = await db.Reviewers.FirstOrDefaultAsync(v => v.ReviewId == reviewId && v.GroupId == group, ct)
                       ?? throw new BusinessRuleException("Reviewer tidak ditemukan.");
        if (reviewer.Status == Reviewer.StatusCompleted) throw new BusinessRuleException("Penilaian ini sudah diselesaikan.");

        var existing = await db.ReviewerRatings.Where(x => x.ReviewId == reviewId && x.ReviewerId == reviewer.Id).ToListAsync(ct);
        var kpiIds = existing.Where(x => x.KpiId != null).Select(x => (long)x.KpiId!.Value).ToList();
        var kpis = await db.Kpis.AsNoTracking().Where(k => kpiIds.Contains(k.Id)).ToDictionaryAsync(k => (int)k.Id, ct);

        foreach (var input in ratings)
        {
            var row = existing.FirstOrDefault(x => x.KpiId == input.KpiId) ?? throw new BusinessRuleException("KPI tidak termasuk dalam review ini.");
            var kpi = kpis[input.KpiId];
            if (input.Rating is decimal r && (r < (kpi.MinRating ?? 0) || r > (kpi.MaxRating ?? 100)))
                throw new BusinessRuleException($"Rating \"{kpi.Indicators}\" harus antara {kpi.MinRating} dan {kpi.MaxRating}.");
            row.Rating = input.Rating;
            row.Comment = Clean(input.Comment);
        }
        if (complete && existing.Any(x => x.Rating is null))
            throw new BusinessRuleException("Semua KPI harus diberi rating sebelum penilaian diselesaikan.");

        reviewer.Comment = Clean(comment);
        reviewer.Status = complete ? Reviewer.StatusCompleted : Reviewer.StatusInProgress;
        if (complete) reviewer.CompletedDate = DateTime.Now;
        if (review.StatusId == PerformanceReviewStatus.Activated) review.StatusId = PerformanceReviewStatus.InProgress;
        await db.SaveChangesAsync(ct);
    }

    public async Task FinalizeAsync(int reviewId, string? finalComment, decimal? finalRate, DateTime? completedDate, bool complete, CancellationToken ct = default)
    {
        var review = await db.PerformanceReviews.FirstOrDefaultAsync(r => r.Id == reviewId, ct) ?? throw new BusinessRuleException("Review tidak ditemukan.");
        if (review.StatusId is not (PerformanceReviewStatus.Activated or PerformanceReviewStatus.InProgress))
            throw new BusinessRuleException("Review tidak dalam status yang bisa difinalisasi.");
        if (finalRate is < 0 or > 100) throw new BusinessRuleException("Final rating harus antara 0 dan 100.");
        if (complete)
        {
            if (finalRate is null) throw new BusinessRuleException("Final rating wajib diisi untuk menyelesaikan review.");
            if (string.IsNullOrWhiteSpace(finalComment)) throw new BusinessRuleException("Final comment wajib diisi untuk menyelesaikan review.");
            if (completedDate is null) throw new BusinessRuleException("Completed date wajib diisi.");
        }

        review.FinalComment = Clean(finalComment);
        review.FinalRate = finalRate;
        review.CompletedDate = completedDate?.Date;
        if (complete)
        {
            review.StatusId = PerformanceReviewStatus.Completed;
            var sup = await db.Reviewers.FirstOrDefaultAsync(v => v.ReviewId == reviewId && v.GroupId == Reviewer.GroupSupervisor, ct);
            if (sup is not null && sup.Status != Reviewer.StatusCompleted)
            {
                sup.Status = Reviewer.StatusCompleted;
                sup.CompletedDate = DateTime.Now;
            }
        }
        else if (review.StatusId == PerformanceReviewStatus.Activated) review.StatusId = PerformanceReviewStatus.InProgress;
        await db.SaveChangesAsync(ct);
    }

    public async Task<List<EmployeeOption>> GetSupervisorsAsync(int empNumber, CancellationToken ct = default) =>
        (await (from r in db.EmpReportTos.AsNoTracking()
               join e in db.Employees.AsNoTracking() on r.SupervisorEmpNumber equals e.EmpNumber
               where r.SubordinateEmpNumber == empNumber && e.TerminationId == null && e.PurgedAt == null
               orderby e.FirstName, e.LastName
               select new EmployeeOption(e.EmpNumber, e.FirstName + " " + e.LastName)).ToListAsync(ct)).Distinct().ToList();

    private static string? Clean(string? s) => string.IsNullOrWhiteSpace(s) ? null : s.Trim();
}
