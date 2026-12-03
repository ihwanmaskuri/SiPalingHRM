using OrangeHRM.Core;
using OrangeHRM.Core.Models;
using OrangeHRM.Core.Services;
using OrangeHRM.Entities;

namespace OrangeHRM.Tests;

public class PerformanceTests
{
    private static async Task<(PerformanceService Svc, int JobTitleId)> SetupAsync(OrangeHRM.Data.OrangeHRMContext db)
    {
        var jt = new JobTitle { Title = "Developer" };
        db.JobTitles.Add(jt);
        db.EmpReportTos.Add(new EmpReportTo { SupervisorEmpNumber = 1, SubordinateEmpNumber = 2, ReportingMode = 1 });
        await db.SaveChangesAsync();
        db.Employees.Find(2)!.JobTitleId = jt.Id;
        await db.SaveChangesAsync();
        return (new PerformanceService(db), jt.Id);
    }

    private static PerformanceReviewInput Input(int? supervisor = 1) => new()
    {
        EmpNumber = 2, SupervisorEmpNumber = supervisor,
        WorkPeriodStart = new DateTime(2026, 1, 1), WorkPeriodEnd = new DateTime(2026, 12, 31), DueDate = new DateTime(2027, 1, 15),
    };

    [Fact]
    public async Task Kpi_Validation_Default_And_SoftDelete()
    {
        await using var db = TestDb.Create();
        var (svc, jt) = await SetupAsync(db);

        await Assert.ThrowsAsync<BusinessRuleException>(() => svc.SaveKpiAsync(0, jt, "Kualitas kode", 5, 1, false));    // min >= max
        await Assert.ThrowsAsync<BusinessRuleException>(() => svc.SaveKpiAsync(0, jt, " ", 1, 5, false));
        await Assert.ThrowsAsync<BusinessRuleException>(() => svc.SaveKpiAsync(0, 999, "X", 1, 5, false));                // job title
        var a = await svc.SaveKpiAsync(0, jt, "Kualitas kode", 1, 5, true);
        var b = await svc.SaveKpiAsync(0, jt, "Ketepatan waktu", 1, 10, true);
        Assert.Equal(b.Id, (await svc.GetDefaultKpiAsync())!.Id);                                             // hanya satu default
        Assert.Null((await svc.GetKpiAsync(a.Id))!.DefaultKpi);

        Assert.Equal(1, await svc.DeleteKpisAsync(new[] { a.Id }));
        Assert.Single(await svc.GetKpisAsync(jt));
        Assert.NotNull(db.Kpis.Find(a.Id)!.DeletedAt);
    }

    [Fact]
    public async Task Review_Lifecycle_Self_Supervisor_Final()
    {
        await using var db = TestDb.Create();
        var (svc, jt) = await SetupAsync(db);

        await Assert.ThrowsAsync<BusinessRuleException>(() => svc.CreateReviewAsync(Input(2), activate: false));     // diri sendiri
        await Assert.ThrowsAsync<BusinessRuleException>(() => svc.CreateReviewAsync(Input(null), activate: false));
        await Assert.ThrowsAsync<BusinessRuleException>(() => svc.CreateReviewAsync(Input(), activate: true));       // belum ada KPI

        var review = await svc.CreateReviewAsync(Input(), activate: false);
        Assert.Equal(PerformanceReviewStatus.Inactive, review.StatusId);
        Assert.Equal(2, db.Reviewers.Count(v => v.ReviewId == review.Id));
        Assert.Empty(db.ReviewerRatings);

        var k1 = await svc.SaveKpiAsync(0, jt, "Kualitas kode", 1, 5, false);
        var k2 = await svc.SaveKpiAsync(0, jt, "Kerja tim", 1, 5, false);
        await svc.UpdateReviewAsync(review.Id, Input(), activate: true);
        Assert.Equal(2, db.Reviewers.Count(v => v.ReviewId == review.Id));       // reviewer diganti, bukan ditambah
        Assert.Equal(4, db.ReviewerRatings.Count());                              // 2 reviewer x 2 KPI
        await Assert.ThrowsAsync<BusinessRuleException>(() => svc.UpdateReviewAsync(review.Id, Input(), false)); // sudah aktif

        // self evaluation
        await Assert.ThrowsAsync<BusinessRuleException>(() => svc.SaveEvaluationAsync(review.Id, Reviewer.GroupEmployee,
            new[] { new RatingInput((int)k1.Id, 9, null) }, null, false));                                     // di luar 1..5
        await svc.SaveEvaluationAsync(review.Id, Reviewer.GroupEmployee, new[] { new RatingInput((int)k1.Id, 4, "ok") }, "self", false);
        var d = (await svc.GetReviewAsync(review.Id))!;
        Assert.Equal(PerformanceReviewStatus.InProgress, d.Review.StatusId);
        Assert.Equal(4m, d.Self.Ratings.Single(r => r.KpiId == k1.Id).Rating);
        await Assert.ThrowsAsync<BusinessRuleException>(() => svc.SaveEvaluationAsync(review.Id, Reviewer.GroupEmployee,
            Array.Empty<RatingInput>(), null, complete: true));                                                  // KPI k2 belum dinilai
        await svc.SaveEvaluationAsync(review.Id, Reviewer.GroupEmployee, new[] { new RatingInput((int)k2.Id, 3, null) }, "self", complete: true);
        await Assert.ThrowsAsync<BusinessRuleException>(() => svc.SaveEvaluationAsync(review.Id, Reviewer.GroupEmployee,
            Array.Empty<RatingInput>(), null, false));                                                           // sudah selesai

        // supervisor + final
        await svc.SaveEvaluationAsync(review.Id, Reviewer.GroupSupervisor,
            new[] { new RatingInput((int)k1.Id, 5, null), new RatingInput((int)k2.Id, 4, null) }, "bagus", false);
        await Assert.ThrowsAsync<BusinessRuleException>(() => svc.FinalizeAsync(review.Id, "x", null, DateTime.Today, complete: true));
        await svc.FinalizeAsync(review.Id, "Kinerja baik", 4.5m, new DateTime(2027, 1, 10), complete: true);

        d = (await svc.GetReviewAsync(review.Id))!;
        Assert.Equal(PerformanceReviewStatus.Completed, d.Review.StatusId);
        Assert.Equal(4.5m, d.FinalRate);
        Assert.True(d.Supervisor.IsCompleted);
        Assert.Equal("OrangeHRM Admin", d.Supervisor.Name);
        await Assert.ThrowsAsync<BusinessRuleException>(() => svc.FinalizeAsync(review.Id, "x", 1, DateTime.Today, false));

        // daftar
        Assert.Single(await svc.SearchReviewsAsync(new ReviewSearch(), null, supervisorReviewer: 1, hideInactive: true));
        Assert.Empty(await svc.SearchReviewsAsync(new ReviewSearch(), null, supervisorReviewer: 2, hideInactive: true));
        Assert.Single(await svc.SearchReviewsAsync(new ReviewSearch { StatusId = PerformanceReviewStatus.Completed }, new[] { 2 }, null, false));

        Assert.Equal(1, await svc.DeleteReviewsAsync(new[] { review.Id }));
        Assert.Empty(db.ReviewerRatings);
        Assert.Empty(db.Reviewers);
    }

    [Fact]
    public async Task Tracker_And_Logs()
    {
        await using var db = TestDb.Create();
        var svc = new PerformanceTrackerService(db);

        await Assert.ThrowsAsync<BusinessRuleException>(() => svc.SaveAsync(0, 2, "Q1", new[] { 2 }, 1));          // reviewer = pemilik
        await Assert.ThrowsAsync<BusinessRuleException>(() => svc.SaveAsync(0, 2, "Q1", Array.Empty<int>(), 1));
        var t = await svc.SaveAsync(0, 2, "Onboarding 2026", new[] { 1 }, 1);
        Assert.True(await svc.IsReviewerAsync(t.Id, 1));

        await Assert.ThrowsAsync<BusinessRuleException>(() => svc.SaveLogAsync(0, t.Id, 1, 1, "", "x", true));
        var log = await svc.SaveLogAsync(0, t.Id, 1, 1, "Menyelesaikan modul", "Cepat dan rapi", positive: true);
        await svc.SaveLogAsync(0, t.Id, 1, 1, "Terlambat rapat", "Dua kali minggu ini", positive: false);
        var logs = await svc.GetLogsAsync(t.Id);
        Assert.Equal(2, logs.Count);
        Assert.Single(logs, l => !l.Positive);

        await Assert.ThrowsAsync<BusinessRuleException>(() => svc.SaveAsync(t.Id, 1, "Onboarding 2026", new[] { 2 }, 1)); // ganti employee saat ada log
        Assert.Equal(1, (await svc.ListAsync(2, null, null)).Single().Reviewers.Count);
        Assert.Equal(2, (await svc.ListAsync(null, 1, null)).Single().LogCount);

        await svc.DeleteLogsAsync(new[] { log.Id });
        Assert.Single(await svc.GetLogsAsync(t.Id));
        await svc.DeleteAsync(new[] { t.Id });
        Assert.Empty(await svc.ListAsync(null, null, null));
        Assert.Null(await svc.GetAsync(t.Id));
    }
}
