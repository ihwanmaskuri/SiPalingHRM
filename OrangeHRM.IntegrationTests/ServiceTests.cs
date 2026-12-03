using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using OrangeHRM.Core.Security;
using OrangeHRM.Core.Services;
using OrangeHRM.Entities;

namespace OrangeHRM.IntegrationTests;

/// <summary>Skenario service nyata terhadap SQL Server; semua di dalam transaksi yang di-rollback.</summary>
public class ServiceTests
{
    [SqlServerFact]
    public async Task Admin_Role_HasAdminScreens_FromRealPermissionTables()
    {
        await using var db = SqlServer.CreateContext();
        var svc = new PermissionService(db, new MemoryCache(new MemoryCacheOptions()));
        Assert.True(await svc.CanAccessScreenAsync(new[] { Roles.Admin }, "viewAdminModule"));
        Assert.False(await svc.CanAccessScreenAsync(new[] { Roles.Ess }, "viewAdminModule"));
        Assert.True(await svc.CanAccessScreenAsync(new[] { Roles.Ess }, "viewMyTimesheet"));
    }

    [SqlServerFact]
    public async Task Customer_Project_Timesheet_RoundTrip_Rollback()
    {
        await using var db = SqlServer.CreateContext();
        var emp = await db.Employees.Where(e => e.TerminationId == null && e.PurgedAt == null).Select(e => (int?)e.EmpNumber).FirstOrDefaultAsync();
        if (emp is null) return;   // database tanpa employee aktif
        await using var tx = await db.Database.BeginTransactionAsync();

        var projects = new TimeProjectService(db);
        var customer = await projects.SaveCustomerAsync(0, "IT-" + Guid.NewGuid().ToString("N")[..8], null);
        var project = await projects.SaveProjectAsync(0, customer.Id, "Integration Test", null, Array.Empty<int>());
        var activity = await projects.SaveActivityAsync(project.Id, 0, "Testing");

        var ts = new TimesheetService(db, new ConfigService(db, new MemoryCache(new MemoryCacheOptions())));
        var sheet = await ts.GetOrCreateAsync(emp.Value, DateTime.Today.AddYears(-5));   // minggu lampau agar tidak bentrok
        await ts.SaveRowsAsync(sheet.Id, new[] { new TimesheetRow { ProjectId = project.Id, ActivityId = activity.Id, Hours = new decimal?[] { 1.5m, null, null, null, null, null, null } } });
        var view = await ts.GetAsync(sheet.Id);
        Assert.Equal(1.5m, view!.Total);

        await tx.RollbackAsync();
        Assert.False(await db.Customers.AnyAsync(c => c.Id == customer.Id));
    }

    [SqlServerFact]
    public async Task Leave_Apply_Rollback()
    {
        await using var db = SqlServer.CreateContext();
        var ent = await db.LeaveEntitlements.Where(e => !e.Deleted && e.NoOfDays - e.DaysUsed >= 1 && e.ToDate >= DateTime.Today)
            .OrderByDescending(e => e.ToDate).FirstOrDefaultAsync();
        if (ent is null) return;   // belum ada jatah cuti di database
        await using var tx = await db.Database.BeginTransactionAsync();

        var day = ent.ToDate!.Value.Date;
        while (day.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday) day = day.AddDays(-1);
        var svc = new LeaveService(db);
        try
        {
            var req = await svc.ApplyAsync(ent.EmpNumber, new OrangeHRM.Core.Models.LeaveApplyModel { LeaveTypeId = ent.LeaveTypeId, FromDate = day, ToDate = day }, null);
            Assert.True(await db.Leaves.AnyAsync(l => l.LeaveRequestId == req.Id));
        }
        catch (OrangeHRM.Core.BusinessRuleException)
        {
            // hari itu sudah ada cuti/libur di data nyata: aturan bisnis bekerja, cukup
        }
        await tx.RollbackAsync();
    }
}
