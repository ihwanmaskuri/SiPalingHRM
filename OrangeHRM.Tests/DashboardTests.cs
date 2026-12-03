using OrangeHRM.Core.Services;
using OrangeHRM.Entities;

namespace OrangeHRM.Tests;

public class DashboardTests
{
    [Fact]
    public async Task TimeAtWork_SumsWeekPerDay()
    {
        await using var db = TestDb.Create();
        var monday = TimesheetService.WeekOf(DateTime.Today, 1).Start;
        void Rec(DateTime inLocal, double hours) => db.AttendanceRecords.Add(new AttendanceRecord
        {
            EmpNumber = 2, PunchInUserTime = inLocal, PunchInUtcTime = inLocal.ToUniversalTime(),
            PunchOutUserTime = inLocal.AddHours(hours), PunchOutUtcTime = inLocal.ToUniversalTime().AddHours(hours), State = AttendanceRecord.StatePunchedOut,
        });
        Rec(monday.AddHours(8), 4);
        Rec(monday.AddHours(13), 4.5);
        Rec(monday.AddDays(1).AddHours(9), 8);
        Rec(monday.AddDays(-1).AddHours(9), 8);   // minggu lalu, tidak dihitung
        await db.SaveChangesAsync();

        var t = await new DashboardService(db).GetTimeAtWorkAsync(2, monday.AddDays(1));
        Assert.Equal(monday, t.WeekStart);
        Assert.Equal(8.5m, t.WeekHours[0]);
        Assert.Equal(8m, t.TodayHours);
        Assert.Equal(16.5m, t.WeekTotal);
        Assert.Equal(AttendanceRecord.StatePunchedOut, t.State);
    }

    [Fact]
    public async Task MyActions_OnLeaveToday_Distribution()
    {
        await using var db = TestDb.Create();
        var today = new DateTime(2026, 12, 3);
        db.LeaveRequests.Add(new LeaveRequest { Id = 50, LeaveTypeId = 1, EmpNumber = 2, DateApplied = today,
            Leaves = { new Leave { Id = 500, Date = today, LengthDays = 1, Status = LeaveStatusCode.PendingApproval, LeaveTypeId = 1, EmpNumber = 2 } } });
        db.Timesheets.Add(new Timesheet { Id = 9, EmpNumber = 2, State = Timesheet.Submitted, StartDate = today, EndDate = today.AddDays(6) });
        db.Subunits.AddRange(new Subunit { Id = 1, Name = "Org", Lft = 1, Rgt = 6, Level = 0 }, new Subunit { Id = 2, Name = "IT", Lft = 2, Rgt = 5, Level = 1 },
            new Subunit { Id = 3, Name = "Dev", Lft = 3, Rgt = 4, Level = 2 });
        db.Employees.Find(2)!.SubunitId = 3;   // dihitung ke induk level 1 (IT)
        await db.SaveChangesAsync();
        var svc = new DashboardService(db);

        var admin = await svc.GetMyActionsAsync(1, null);
        Assert.Equal(1, admin.LeaveToApprove);
        Assert.Equal(1, admin.TimesheetsToApprove);
        Assert.Equal(0, (await svc.GetMyActionsAsync(2, Array.Empty<int>())).Total);   // ESS tanpa bawahan
        Assert.Equal(1, (await svc.GetMyActionsAsync(1, new[] { 2 })).LeaveToApprove);   // supervisor

        var leave = Assert.Single(await svc.GetEmployeesOnLeaveTodayAsync(null, today));
        Assert.Equal("Annual Leave", leave.LeaveType);
        Assert.Empty(await svc.GetEmployeesOnLeaveTodayAsync(new[] { 1 }, today));

        var dist = await svc.GetSubunitDistributionAsync();
        Assert.Equal(1, dist.Single(d => d.Name == "IT").Count);
        Assert.Equal(1, dist.Single(d => d.Name == "Unassigned").Count);
        Assert.Equal(2, (await svc.GetLocationDistributionAsync()).Single(d => d.Name == "Unassigned").Count);
    }
}
