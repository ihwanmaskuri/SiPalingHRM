using OrangeHRM.Core;
using OrangeHRM.Core.Services;
using OrangeHRM.Entities;

namespace OrangeHRM.Tests;

public class AttendanceTests
{
    private static readonly DateTime Day = DateTime.Today.AddDays(-3);
    private static DateTime At(int hour, int minute = 0) => Day.AddHours(hour).AddMinutes(minute);

    [Fact]
    public async Task ManualPunch_RejectsOverlap_AndFuture()
    {
        await using var db = TestDb.Create();
        var svc = new AttendanceService(db);

        await svc.PunchInAsync(2, "pagi", At(8), default);
        await Assert.ThrowsAsync<BusinessRuleException>(() => svc.PunchOutAsync(2, null, At(7)));   // sebelum punch in
        var rec = await svc.PunchOutAsync(2, "siang", At(12));
        Assert.Equal(AttendanceRecord.StatePunchedOut, rec.State);
        Assert.Equal(4, (rec.PunchOutUtcTime!.Value - rec.PunchInUtcTime!.Value).TotalHours);

        await Assert.ThrowsAsync<BusinessRuleException>(() => svc.PunchInAsync(2, null, At(11)));       // di dalam 08-12
        await Assert.ThrowsAsync<BusinessRuleException>(() => svc.PunchInAsync(2, null, DateTime.Now.AddHours(2))); // masa depan

        await svc.PunchInAsync(2, null, At(13), default);
        await svc.PunchOutAsync(2, null, At(17, 30));
        await svc.PunchInAsync(1, null, At(9), default);                                                // employee lain boleh
        Assert.Equal(3, db.AttendanceRecords.Count());
    }

    [Fact]
    public async Task Update_ValidatesOrderAndOverlap_Delete_Summary()
    {
        await using var db = TestDb.Create();
        var svc = new AttendanceService(db);
        var a = await svc.PunchInAsync(2, null, At(8), default);
        await svc.PunchOutAsync(2, null, At(12));
        var b = await svc.PunchInAsync(2, null, At(13), default);
        await svc.PunchOutAsync(2, null, At(17));

        await Assert.ThrowsAsync<BusinessRuleException>(() => svc.UpdateRecordAsync(a.Id, At(9), null, At(8), null));     // out < in
        await Assert.ThrowsAsync<BusinessRuleException>(() => svc.UpdateRecordAsync(a.Id, At(8), null, At(14), null));    // overlap dengan b
        await Assert.ThrowsAsync<BusinessRuleException>(() => svc.UpdateRecordAsync(a.Id, At(8), null, null, null));       // punch out wajib

        await svc.UpdateRecordAsync(a.Id, At(7, 30), "  revisi ", At(12, 30), null);
        var edited = (await svc.GetRecordAsync(a.Id))!;
        Assert.Equal(At(7, 30), edited.PunchInUserTime);
        Assert.Equal("revisi", edited.PunchInNote);

        var rows = await svc.SummaryAsync(new AttendanceSummaryFilter { From = Day, To = Day }, null);
        Assert.Equal(9m, rows.Single(r => r.EmpNumber == 2).TotalHours);   // 5 + 4
        Assert.Equal(0m, rows.Single(r => r.EmpNumber == 1).TotalHours);
        Assert.Single(await svc.SummaryAsync(new AttendanceSummaryFilter(), new[] { 2 }));

        Assert.Equal(1, await svc.DeleteRecordsAsync(new[] { b.Id }));
        Assert.Equal(5m, (await svc.SummaryAsync(new AttendanceSummaryFilter { EmpNumber = 2 }, null)).Single().TotalHours);
    }

    [Fact]
    public async Task Config_TogglesWorkflowRows()
    {
        await using var db = TestDb.Create();
        var svc = new AttendanceConfigService(db);
        Assert.Equal(new AttendanceConfig(false, false, false), await svc.GetAsync());

        await svc.SaveAsync(new AttendanceConfig(true, true, true));
        Assert.Equal(new AttendanceConfig(true, true, true), await svc.GetAsync());
        Assert.Equal(2 + 5 + 7, db.WorkflowStateMachines.Count());

        await svc.SaveAsync(new AttendanceConfig(false, true, false));    // simpan ulang tidak menduplikasi
        Assert.Equal(new AttendanceConfig(false, true, false), await svc.GetAsync());
        Assert.Equal(5, db.WorkflowStateMachines.Count());
    }
}
