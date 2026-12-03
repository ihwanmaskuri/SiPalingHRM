using Microsoft.Extensions.Logging.Abstractions;
using OrangeHRM.Core.Models;
using OrangeHRM.Core.Services;
using OrangeHRM.Entities;

namespace OrangeHRM.Tests;

public class NotificationTests
{
    private static readonly DateTime Monday = new(2026, 11, 30);

    private class FakeSender : IEmailSender
    {
        public List<(string To, string Subject)> Sent { get; } = new();
        public bool Fail { get; set; }
        public Task SendAsync(string to, string subject, string body, bool isHtml = false, CancellationToken ct = default)
        {
            if (Fail) throw new InvalidOperationException("SMTP down");
            Sent.Add((to, subject));
            return Task.CompletedTask;
        }
    }

    private static async Task<OrangeHRM.Data.OrangeHRMContext> SetupAsync()
    {
        var db = TestDb.Create();
        db.Employees.Find(1)!.WorkEmail = "admin@x.id";
        db.Employees.Find(2)!.OtherEmail = "budi@x.id";
        db.EmpReportTos.Add(new EmpReportTo { SupervisorEmpNumber = 1, SubordinateEmpNumber = 2, ReportingMode = 1 });
        db.EmailNotifications.Add(new EmailNotification { Id = 3, Name = "Leave Approvals", IsEnable = 1,
            Subscribers = { new EmailSubscriber { Id = 1, Name = "HR", Email = "hr@x.id" } } });
        await db.SaveChangesAsync();
        return db;
    }

    [Fact]
    public async Task Leave_Apply_GoesToSupervisor_Approve_GoesToEmployeeAndSubscriber()
    {
        await using var db = await SetupAsync();
        var notify = new NotificationService(db, NullLogger<NotificationService>.Instance);
        var leave = new LeaveService(db, notify);

        var req = await leave.ApplyAsync(2, new LeaveApplyModel { LeaveTypeId = 1, FromDate = Monday, ToDate = Monday.AddDays(1) }, null);
        var q = db.MailQueue.ToList();
        Assert.Equal("admin@x.id", Assert.Single(q).ToList);
        Assert.Contains("Leave Application", q[0].Subject);
        Assert.Contains("2 day(s)", q[0].Body);

        await leave.ApproveAsync(req.Id);
        var approve = db.MailQueue.Where(m => m.Subject!.StartsWith("Leave Approved")).Select(m => m.ToList).OrderBy(x => x).ToList();
        Assert.Equal(new[] { "budi@x.id", "hr@x.id" }, approve);
        Assert.All(db.MailQueue, m => Assert.Equal(MailQueueItem.Pending, m.Status));
    }

    [Fact]
    public async Task Timesheet_Submit_NotifiesSupervisor()
    {
        await using var db = await SetupAsync();
        db.Timesheets.Add(new Timesheet { Id = 7, EmpNumber = 2, State = Timesheet.Submitted, StartDate = Monday, EndDate = Monday.AddDays(6) });
        await db.SaveChangesAsync();
        var notify = new NotificationService(db, NullLogger<NotificationService>.Instance);

        await notify.TimesheetAsync(Timesheet.Submitted, 7, null);
        await notify.TimesheetAsync(Timesheet.Rejected, 7, "jam kurang");
        Assert.Equal(new[] { "admin@x.id", "budi@x.id" }, db.MailQueue.OrderBy(m => m.Id).Select(m => m.ToList).ToArray());
        Assert.Contains("jam kurang", db.MailQueue.OrderBy(m => m.Id).Last().Body);
    }

    [Fact]
    public async Task Processor_SendsWhenConfigured_KeepsPendingOnFailure()
    {
        await using var db = await SetupAsync();
        db.MailQueue.Add(new MailQueueItem { ToList = "a@x.id", Subject = "S", Body = "B", CreatedAt = DateTime.Now, Status = MailQueueItem.Pending });
        await db.SaveChangesAsync();
        var sender = new FakeSender();
        var proc = new MailQueueProcessor(db, sender, NullLogger<MailQueueProcessor>.Instance);

        Assert.Equal(0, await proc.ProcessAsync());                    // belum ada konfigurasi SMTP
        db.EmailConfigurations.Add(new EmailConfiguration { Id = 1, MailType = "smtp", SentAs = "hrm@x.id", SmtpHost = "smtp.x.id", SmtpPort = 587 });
        await db.SaveChangesAsync();

        sender.Fail = true;
        Assert.Equal(0, await proc.ProcessAsync());
        Assert.Equal(MailQueueItem.Pending, db.MailQueue.Single().Status);   // dicoba lagi nanti

        sender.Fail = false;
        Assert.Equal(1, await proc.ProcessAsync());
        Assert.Equal(MailQueueItem.Sent, db.MailQueue.Single().Status);
        Assert.Equal("a@x.id", Assert.Single(sender.Sent).To);
    }
}
