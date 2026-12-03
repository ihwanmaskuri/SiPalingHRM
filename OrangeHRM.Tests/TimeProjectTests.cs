using OrangeHRM.Core;
using OrangeHRM.Core.Services;
using OrangeHRM.Entities;

namespace OrangeHRM.Tests;

public class TimeProjectTests
{
    [Fact]
    public async Task Customer_Project_Activity_Lifecycle()
    {
        await using var db = TestDb.Create();
        var svc = new TimeProjectService(db);

        var acme = await svc.SaveCustomerAsync(0, "ACME", "Klien utama");
        await Assert.ThrowsAsync<BusinessRuleException>(() => svc.SaveCustomerAsync(0, "ACME", null));

        var p = await svc.SaveProjectAsync(0, acme.Id, "Portal HR", null, new[] { 2 });
        await Assert.ThrowsAsync<BusinessRuleException>(() => svc.SaveProjectAsync(0, acme.Id, "Portal HR", null, Array.Empty<int>()));
        Assert.True(await svc.IsProjectAdminAsync(p.Id, 2));

        // ganti admin: 2 -> 1
        await svc.SaveProjectAsync(p.Id, acme.Id, "Portal HR", "v2", new[] { 1 });
        Assert.False(await svc.IsProjectAdminAsync(p.Id, 2));
        Assert.True(await svc.IsProjectAdminAsync(p.Id, 1));

        var dev = await svc.SaveActivityAsync(p.Id, 0, "Development");
        await svc.SaveActivityAsync(p.Id, 0, "Testing");
        await Assert.ThrowsAsync<BusinessRuleException>(() => svc.SaveActivityAsync(p.Id, 0, " Testing ")); // duplikat (setelah trim)

        var list = await svc.GetProjectsAsync(onlyAdminOf: 1);
        var item = Assert.Single(list);
        Assert.Equal(2, item.ActivityCount);
        Assert.Empty(await svc.GetProjectsAsync(onlyAdminOf: 2));

        // customer tidak bisa dihapus selama project aktif
        await Assert.ThrowsAsync<BusinessRuleException>(() => svc.DeleteCustomerAsync(acme.Id));

        // activity terpakai di timesheet tidak bisa dihapus
        db.TimesheetItems.Add(new TimesheetItem { TimesheetId = 1, Date = DateTime.Today, ProjectId = p.Id, ActivityId = dev.Id, EmpNumber = 2, Duration = 3600 });
        await db.SaveChangesAsync();
        await Assert.ThrowsAsync<BusinessRuleException>(() => svc.DeleteActivityAsync(p.Id, dev.Id));
        await Assert.ThrowsAsync<BusinessRuleException>(() => svc.DeleteProjectAsync(p.Id));
    }

    [Fact]
    public async Task CopyActivities_SkipsExistingNames()
    {
        await using var db = TestDb.Create();
        var svc = new TimeProjectService(db);
        var c = await svc.SaveCustomerAsync(0, "Internal", null);
        var a = await svc.SaveProjectAsync(0, c.Id, "A", null, Array.Empty<int>());
        var b = await svc.SaveProjectAsync(0, c.Id, "B", null, Array.Empty<int>());
        await svc.SaveActivityAsync(a.Id, 0, "Meeting");
        await svc.SaveActivityAsync(a.Id, 0, "Coding");
        await svc.SaveActivityAsync(b.Id, 0, "meeting");

        Assert.Equal(1, await svc.CopyActivitiesAsync(a.Id, b.Id));
        Assert.Equal(2, (await svc.GetActivitiesAsync(b.Id)).Count);
    }
}
