using OrangeHRM.Core;
using OrangeHRM.Core.Models;
using OrangeHRM.Core.Services;
using OrangeHRM.Entities;

namespace OrangeHRM.Tests;

public class LeaveServiceTests
{
    // 2026-11-30 adalah hari Senin
    private static readonly DateTime Monday = new(2026, 11, 30);

    [Fact]
    public void BuildLeaveDays_FullWeek_MarksWeekend()
    {
        var days = LeaveService.BuildLeaveDays(1, 1, Monday, Monday.AddDays(6),
            new WorkWeek { Sat = 8, Sun = 8 }, Array.Empty<Holiday>()).ToList();

        Assert.Equal(7, days.Count);
        Assert.Equal(5, days.Count(d => d.Status == LeaveStatusCode.PendingApproval));
        Assert.Equal(2, days.Count(d => d.Status == LeaveStatusCode.Weekend));
        Assert.Equal(5m, days.Sum(d => d.LengthDays ?? 0));
        Assert.All(days.Where(d => d.Status == LeaveStatusCode.PendingApproval), d => Assert.Equal(8m, d.LengthHours));
    }

    [Fact]
    public void BuildLeaveDays_HolidayAndHalfDay()
    {
        var holidays = new[] { new Holiday { Date = Monday.AddDays(1), Length = 0 } }; // Selasa libur penuh
        var ww = new WorkWeek { Fri = 4, Sat = 8, Sun = 8 };                           // Jumat setengah hari

        var days = LeaveService.BuildLeaveDays(1, 1, Monday, Monday.AddDays(4), ww, holidays).ToList();

        Assert.Equal(LeaveStatusCode.Holiday, days[1].Status);
        Assert.Equal(0.5m, days[4].LengthDays);
        Assert.Equal(3.5m, days.Sum(d => d.LengthDays ?? 0));
    }

    [Fact]
    public async Task Apply_CreatesRequestWithDailyLeaves_AndRejectsOverlap()
    {
        await using var db = TestDb.Create();
        var svc = new LeaveService(db);
        var model = new LeaveApplyModel { LeaveTypeId = 1, FromDate = Monday, ToDate = Monday.AddDays(2), Comment = "Liburan" };

        var req = await svc.ApplyAsync(2, model, userId: null);

        Assert.True(req.Id > 0);
        Assert.Equal(3, db.Leaves.Count(l => l.LeaveRequestId == req.Id));
        Assert.Single(db.LeaveRequestComments);

        var overlap = new LeaveApplyModel { LeaveTypeId = 1, FromDate = Monday.AddDays(2), ToDate = Monday.AddDays(3) };
        await Assert.ThrowsAsync<BusinessRuleException>(() => svc.ApplyAsync(2, overlap, null));
    }

    [Fact]
    public async Task Apply_OnlyWeekend_Throws()
    {
        await using var db = TestDb.Create();
        var svc = new LeaveService(db);
        var model = new LeaveApplyModel { LeaveTypeId = 1, FromDate = Monday.AddDays(5), ToDate = Monday.AddDays(6) };

        await Assert.ThrowsAsync<BusinessRuleException>(() => svc.ApplyAsync(2, model, null));
    }

    [Fact]
    public async Task Cancel_ByOtherEmployee_Throws_ByOwner_Succeeds()
    {
        await using var db = TestDb.Create();
        var svc = new LeaveService(db);
        var req = await svc.ApplyAsync(2, new LeaveApplyModel { LeaveTypeId = 1, FromDate = Monday, ToDate = Monday }, null);

        await Assert.ThrowsAsync<BusinessRuleException>(() => svc.CancelAsync(req.Id, ownerEmpNumber: 1));
        Assert.True(await svc.CancelAsync(req.Id, ownerEmpNumber: 2));
        Assert.All(db.Leaves.Where(l => l.LeaveRequestId == req.Id), l => Assert.Equal(LeaveStatusCode.Cancelled, l.Status));
    }

    [Fact]
    public async Task Approve_SetsPendingToScheduled()
    {
        await using var db = TestDb.Create();
        var svc = new LeaveService(db);
        var req = await svc.ApplyAsync(2, new LeaveApplyModel { LeaveTypeId = 1, FromDate = Monday, ToDate = Monday.AddDays(1) }, null);

        Assert.True(await svc.ApproveAsync(req.Id));
        Assert.All(db.Leaves.Where(l => l.LeaveRequestId == req.Id), l => Assert.Equal(LeaveStatusCode.Scheduled, l.Status));
        await Assert.ThrowsAsync<BusinessRuleException>(() => svc.ApproveAsync(req.Id));
    }
}
