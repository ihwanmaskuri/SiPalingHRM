using Microsoft.Extensions.Caching.Memory;
using OrangeHRM.Core;
using OrangeHRM.Core.Services;
using OrangeHRM.Entities;

namespace OrangeHRM.Tests;

public class TimesheetTests
{
    [Theory]
    [InlineData("2026-12-03", 1, "2026-11-30")]   // Kamis, minggu mulai Senin
    [InlineData("2026-11-30", 1, "2026-11-30")]   // Senin itu sendiri
    [InlineData("2026-12-06", 1, "2026-11-30")]   // Minggu = hari terakhir
    [InlineData("2026-12-03", 7, "2026-11-29")]   // minggu mulai Minggu
    [InlineData("2026-12-03", 4, "2026-12-03")]   // minggu mulai Kamis
    public void WeekOf_UsesConfiguredStartDay(string date, int startDay, string expected)
    {
        var (start, end) = TimesheetService.WeekOf(DateTime.Parse(date), startDay);
        Assert.Equal(DateTime.Parse(expected), start);
        Assert.Equal(start.AddDays(6), end);
    }

    private static async Task<(TimesheetService Svc, int ProjectId, int Dev, int Test)> SetupAsync(OrangeHRM.Data.OrangeHRMContext db)
    {
        var projects = new TimeProjectService(db);
        var c = await projects.SaveCustomerAsync(0, "ACME", null);
        var p = await projects.SaveProjectAsync(0, c.Id, "Portal", null, Array.Empty<int>());
        var dev = await projects.SaveActivityAsync(p.Id, 0, "Development");
        var test = await projects.SaveActivityAsync(p.Id, 0, "Testing");
        return (new TimesheetService(db, new ConfigService(db, new MemoryCache(new MemoryCacheOptions()))), p.Id, dev.Id, test.Id);
    }

    private static TimesheetRow Row(int p, int a, params decimal?[] h) =>
        new() { ProjectId = p, ActivityId = a, Hours = h.Concat(new decimal?[7 - h.Length]).ToArray() };

    [Fact]
    public async Task Save_StoresSeconds_AndValidates()
    {
        await using var db = TestDb.Create();
        var (svc, p, dev, test) = await SetupAsync(db);
        var ts = await svc.GetOrCreateAsync(2, new DateTime(2026, 12, 3));
        Assert.Equal(new DateTime(2026, 11, 30), ts.StartDate);
        Assert.Equal(Timesheet.NotSubmitted, ts.State);
        Assert.Equal(ts.Id, (await svc.GetOrCreateAsync(2, new DateTime(2026, 12, 5))).Id); // minggu sama -> timesheet sama

        await svc.SaveRowsAsync(ts.Id, new[] { Row(p, dev, 8, 7.5m), Row(p, test, 0.25m), Row(0, 0, 3) });
        Assert.Equal(new long?[] { 900, 27000, 28800 }, db.TimesheetItems.Select(i => i.Duration).OrderBy(x => x).ToArray());
        var view = (await svc.GetAsync(ts.Id))!;
        Assert.Equal(15.75m, view.Total);
        Assert.Equal(8.25m, view.DayTotals[0]);

        await Assert.ThrowsAsync<BusinessRuleException>(() => svc.SaveRowsAsync(ts.Id, new[] { Row(p, dev, 1), Row(p, dev, 2) }));   // baris duplikat
        await Assert.ThrowsAsync<BusinessRuleException>(() => svc.SaveRowsAsync(ts.Id, new[] { Row(p, dev, 25) }));                  // >24 per sel
        await Assert.ThrowsAsync<BusinessRuleException>(() => svc.SaveRowsAsync(ts.Id, new[] { Row(p, dev, 16), Row(p, test, 9) }));  // >24 per hari
        await Assert.ThrowsAsync<BusinessRuleException>(() => svc.SaveRowsAsync(ts.Id, new[] { Row(p, 9999, 1) }));                 // activity tidak valid
        Assert.Equal(3, db.TimesheetItems.Count()); // data lama tetap
    }

    [Fact]
    public async Task Workflow_Submit_Reject_Approve_Reset()
    {
        await using var db = TestDb.Create();
        var (svc, p, dev, _) = await SetupAsync(db);
        var ts = await svc.GetOrCreateAsync(2, new DateTime(2026, 12, 3));

        await Assert.ThrowsAsync<BusinessRuleException>(() => svc.SubmitAsync(ts.Id, 1, null));   // kosong
        await svc.SaveRowsAsync(ts.Id, new[] { Row(p, dev, 8) });
        await Assert.ThrowsAsync<BusinessRuleException>(() => svc.ApproveAsync(ts.Id, 1, null));  // belum submit

        await svc.SubmitAsync(ts.Id, 2, "minggu ini");
        await Assert.ThrowsAsync<BusinessRuleException>(() => svc.RejectAsync(ts.Id, 1, " "));    // alasan wajib
        await svc.RejectAsync(ts.Id, 1, "kurang jam");
        Assert.Equal(Timesheet.Rejected, (await svc.GetAsync(ts.Id))!.State);

        await svc.SubmitAsync(ts.Id, 2, null);
        await svc.ApproveAsync(ts.Id, 1, null);
        await Assert.ThrowsAsync<BusinessRuleException>(() => svc.SaveRowsAsync(ts.Id, new[] { Row(p, dev, 1) })); // approved terkunci
        await svc.ResetAsync(ts.Id, 1, null);

        var view = (await svc.GetAsync(ts.Id))!;
        Assert.Equal(Timesheet.Submitted, view.State);
        Assert.Equal(new[] { "SUBMITTED", "REJECTED", "SUBMITTED", "APPROVED", "RESET" }, view.Actions.Select(a => a.Action).ToArray());

        var list = await svc.ListAsync(new[] { 2 }, Timesheet.Submitted, null, null);
        Assert.Equal(8m, Assert.Single(list).TotalHours);
        Assert.Empty(await svc.ListAsync(new[] { 1 }, null, null, null));
    }
}
