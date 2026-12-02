using Microsoft.Extensions.Caching.Memory;
using OrangeHRM.Core;
using OrangeHRM.Core.Models;
using OrangeHRM.Core.Services;
using OrangeHRM.Entities;

namespace OrangeHRM.Tests;

public class LeaveEntitlementTests
{
    private static readonly DateTime Monday = new(2026, 11, 30);

    private static (LeaveService leave, LeaveEntitlementService ent, OrangeHRM.Data.OrangeHRMContext db) Create()
    {
        var db = TestDb.Create();
        var cfg = new ConfigService(db, new MemoryCache(new MemoryCacheOptions()));
        return (new LeaveService(db), new LeaveEntitlementService(db, new LeavePeriodService(db), cfg), db);
    }

    [Theory]
    [InlineData("2026-12-01", 1, 1, "2026-01-01", "2026-12-31")]
    [InlineData("2026-03-15", 4, 1, "2025-04-01", "2026-03-31")]
    [InlineData("2026-04-01", 4, 1, "2026-04-01", "2027-03-31")]
    public void LeavePeriod_Compute(string date, int month, int day, string start, string end)
    {
        var p = LeavePeriodService.Compute(DateTime.Parse(date), month, day);
        Assert.Equal(DateTime.Parse(start), p.Start);
        Assert.Equal(DateTime.Parse(end), p.End);
    }

    [Fact]
    public async Task Apply_ConsumesEntitlement_CancelReleasesIt()
    {
        var (leave, ent, db) = Create();
        await using var _ = db;

        var req = await leave.ApplyAsync(2, new LeaveApplyModel { LeaveTypeId = 1, FromDate = Monday, ToDate = Monday.AddDays(2) }, null);
        Assert.Equal(3m, db.LeaveEntitlements.Single(e => e.Id == 1).DaysUsed);
        Assert.Equal(3, db.LeaveLeaveEntitlements.Count());

        var balance = (await ent.GetBalancesAsync(2, Monday)).Single(b => b.LeaveTypeId == 1);
        Assert.Equal(12m, balance.Entitled);
        Assert.Equal(3m, balance.Pending);
        Assert.Equal(9m, balance.Available);

        // batalkan satu hari -> jatah kembali 1
        var firstDay = db.Leaves.Where(l => l.LeaveRequestId == req.Id).OrderBy(l => l.Date).First();
        await leave.ChangeLeaveDayAsync(firstDay.Id, "cancel");
        Assert.Equal(2m, db.LeaveEntitlements.Single(e => e.Id == 1).DaysUsed);

        await leave.CancelAsync(req.Id, ownerEmpNumber: 2);
        Assert.Equal(0m, db.LeaveEntitlements.Single(e => e.Id == 1).DaysUsed);
        Assert.Empty(db.LeaveLeaveEntitlements);
    }

    [Fact]
    public async Task Apply_InsufficientBalance_Throws_AndSavesNothing()
    {
        var (leave, _, db) = Create();
        await using var __ = db;

        // 12 hari jatah, minta 15 hari kerja (3 minggu)
        await Assert.ThrowsAsync<BusinessRuleException>(() =>
            leave.ApplyAsync(2, new LeaveApplyModel { LeaveTypeId = 1, FromDate = new DateTime(2026, 6, 1), ToDate = new DateTime(2026, 6, 19) }, null));
        Assert.Empty(db.LeaveRequests);
        Assert.Equal(0m, db.LeaveEntitlements.Single(e => e.Id == 1).DaysUsed);

        // employee 1 tidak punya jatah sama sekali
        await Assert.ThrowsAsync<BusinessRuleException>(() =>
            leave.ApplyAsync(1, new LeaveApplyModel { LeaveTypeId = 1, FromDate = Monday, ToDate = Monday }, null));
    }

    [Fact]
    public async Task Entitlement_AddMergesSamePeriod_DeleteBlockedWhenUsed()
    {
        var (leave, ent, db) = Create();
        await using var _ = db;
        var period = new LeavePeriod(new DateTime(2026, 1, 1), new DateTime(2026, 12, 31));

        var e = await ent.SaveAsync(0, 2, 1, period, 3, "tambahan", userId: 1);
        Assert.Equal(1, e.Id);                 // digabung ke jatah yang sudah ada
        Assert.Equal(15m, e.NoOfDays);

        await leave.ApplyAsync(2, new LeaveApplyModel { LeaveTypeId = 1, FromDate = Monday, ToDate = Monday }, null);
        await Assert.ThrowsAsync<BusinessRuleException>(() => ent.DeleteAsync(1));
        await Assert.ThrowsAsync<BusinessRuleException>(() => ent.SaveAsync(1, 2, 1, period, 0.5m, null, 1)); // < days used
    }

    [Fact]
    public async Task Approve_ThenScheduledCountsInBalance()
    {
        var (leave, ent, db) = Create();
        await using var _ = db;
        var future = DateTime.Today.AddDays(7);
        while (future.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday) future = future.AddDays(1);
        if (future.Year != 2026)
        {
            db.LeaveEntitlements.Add(new LeaveEntitlement { EmpNumber = 2, LeaveTypeId = 1, NoOfDays = 12,
                FromDate = new DateTime(future.Year, 1, 1), ToDate = new DateTime(future.Year, 12, 31) });
            await db.SaveChangesAsync();
        }

        var req = await leave.ApplyAsync(2, new LeaveApplyModel { LeaveTypeId = 1, FromDate = future, ToDate = future }, null);
        await leave.ApproveAsync(req.Id);
        var b = (await ent.GetBalancesAsync(2, future)).Single(x => x.LeaveTypeId == 1);
        Assert.Equal(1m, b.Scheduled);
        Assert.Equal(11m, b.Available);
    }
}

public class LeaveConfigTests
{
    [Fact]
    public async Task WorkWeek_And_Holidays()
    {
        await using var db = TestDb.Create();
        var svc = new LeaveConfigService(db);

        await Assert.ThrowsAsync<BusinessRuleException>(() => svc.SaveWorkWeekAsync(new WorkWeek { Mon = 8, Tue = 8, Wed = 8, Thu = 8, Fri = 8, Sat = 8, Sun = 8 }));
        await svc.SaveWorkWeekAsync(new WorkWeek { Fri = 4, Sat = 8, Sun = 8 });
        Assert.Equal(4, (await svc.GetWorkWeekAsync()).Fri);

        var h = await svc.SaveHolidayAsync(0, "Hari Kemerdekaan", new DateTime(2026, 8, 17), recurring: true, length: 0);
        await Assert.ThrowsAsync<BusinessRuleException>(() => svc.SaveHolidayAsync(0, "Duplikat", new DateTime(2026, 8, 17), false, 0));
        var list = await svc.GetHolidaysAsync(new DateTime(2027, 1, 1), new DateTime(2027, 12, 31));
        Assert.Contains(list, x => x.Id == h.Id);   // recurring ikut tampil di tahun lain
        Assert.True(await svc.DeleteHolidayAsync(h.Id));
    }
}
