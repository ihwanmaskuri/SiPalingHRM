using Microsoft.Extensions.Caching.Memory;
using OrangeHRM.Core.Services;

namespace OrangeHRM.Tests;

public class TimeReportTests
{
    [Fact]
    public async Task Project_Activity_Employee_Reports()
    {
        await using var db = TestDb.Create();
        var projects = new TimeProjectService(db);
        var c = await projects.SaveCustomerAsync(0, "ACME", null);
        var p = await projects.SaveProjectAsync(0, c.Id, "Portal", null, Array.Empty<int>());
        var dev = await projects.SaveActivityAsync(p.Id, 0, "Development");
        var test = await projects.SaveActivityAsync(p.Id, 0, "Testing");
        var ts = new TimesheetService(db, new ConfigService(db, new MemoryCache(new MemoryCacheOptions())));

        // emp 2: minggu 1 (approved) dev 8+4, test 2; minggu 2 (belum submit) dev 3
        var w1 = await ts.GetOrCreateAsync(2, new DateTime(2026, 11, 2));
        await ts.SaveRowsAsync(w1.Id, new[] { Row(p.Id, dev.Id, 8, 4), Row(p.Id, test.Id, 0, 2) });
        await ts.SubmitAsync(w1.Id, 2, null);
        await ts.ApproveAsync(w1.Id, 1, null);
        var w2 = await ts.GetOrCreateAsync(2, new DateTime(2026, 11, 9));
        await ts.SaveRowsAsync(w2.Id, new[] { Row(p.Id, dev.Id, 3) });
        // emp 1: dev 1.5 (belum submit)
        var w3 = await ts.GetOrCreateAsync(1, new DateTime(2026, 11, 2));
        await ts.SaveRowsAsync(w3.Id, new[] { Row(p.Id, dev.Id, 1.5m) });

        var svc = new TimeReportService(db);
        var all = await svc.ProjectAsync(p.Id, new TimeReportFilter());
        Assert.Equal(16.5m, all.Single(r => r.Id == dev.Id).Hours);
        Assert.Equal(2m, all.Single(r => r.Id == test.Id).Hours);

        var approved = await svc.ProjectAsync(p.Id, new TimeReportFilter { ApprovedOnly = true });
        Assert.Equal(12m, approved.Single(r => r.Id == dev.Id).Hours);

        var ranged = await svc.ProjectAsync(p.Id, new TimeReportFilter { From = new DateTime(2026, 11, 3), To = new DateTime(2026, 11, 9) });
        Assert.Equal(7m, ranged.Single(r => r.Id == dev.Id).Hours);   // 4 (3 Nov) + 3 (9 Nov)

        var details = await svc.ActivityDetailsAsync(p.Id, dev.Id, new TimeReportFilter());
        Assert.Equal(15m, details.Single(r => r.Id == 2).Hours);
        Assert.Equal(1.5m, details.Single(r => r.Id == 1).Hours);

        var emp = await svc.EmployeeAsync(2, null, null, new TimeReportFilter());
        Assert.Equal(2, emp.Count);
        Assert.Equal("ACME - Portal", emp[0].ProjectName);
        Assert.Equal(15m, emp.Single(r => r.ActivityId == dev.Id).Hours);
        Assert.Single(await svc.EmployeeAsync(2, p.Id, test.Id, new TimeReportFilter()));
    }

    private static TimesheetRow Row(int p, int a, params decimal?[] h) =>
        new() { ProjectId = p, ActivityId = a, Hours = h.Concat(new decimal?[7 - h.Length]).ToArray() };
}
