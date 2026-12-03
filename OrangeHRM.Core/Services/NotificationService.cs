using System.Text;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using OrangeHRM.Core.Security;
using OrangeHRM.Data;
using OrangeHRM.Entities;

namespace OrangeHRM.Core.Services;

/// <summary>
/// Notifikasi email. Email dimasukkan ke ohrm_mail_queue lalu dikirim oleh MailQueueWorker,
/// sehingga kegagalan SMTP tidak menggagalkan transaksi utama.
/// Cuti mengikuti matriks penerima ohrm_email_template (ess / supervisor / subscriber).
/// </summary>
public interface INotificationService
{
    /// <param name="action">apply | assign | approve | reject | cancel</param>
    Task LeaveAsync(string action, long requestId, IReadOnlyCollection<int>? leaveIds = null, CancellationToken ct = default);
    /// <param name="action">SUBMITTED | APPROVED | REJECTED | RESET</param>
    Task TimesheetAsync(string action, long timesheetId, string? comment, CancellationToken ct = default);
    Task InterviewScheduledAsync(int interviewId, CancellationToken ct = default);
}

public class NotificationService(OrangeHRMContext db, ILogger<NotificationService> log, UserAccess? access = null) : INotificationService
{
    /// <summary>Nama baris ohrm_email_notification (daftar subscriber) per aksi cuti.</summary>
    public static readonly IReadOnlyDictionary<string, string> LeaveSubscriberLists = new Dictionary<string, string>
    {
        ["apply"] = "Leave Applications", ["assign"] = "Leave Assignments", ["approve"] = "Leave Approvals",
        ["cancel"] = "Leave Cancellations", ["reject"] = "Leave Rejections",
    };

    private int? Performer => access?.EmpNumber;

    // ================================================================== leave

    public async Task LeaveAsync(string action, long requestId, IReadOnlyCollection<int>? leaveIds = null, CancellationToken ct = default)
    {
        try
        {
            var request = await db.LeaveRequests.AsNoTracking().Include(r => r.LeaveType).Include(r => r.Leaves)
                .FirstOrDefaultAsync(r => r.Id == requestId, ct);
            if (request is null) return;
            var leaves = request.Leaves.Where(l => leaveIds is null || leaveIds.Contains(l.Id)).OrderBy(l => l.Date).ToList();
            if (leaves.Count == 0) return;
            var owner = await PersonAsync(request.EmpNumber, ct);
            if (owner is null) return;
            // diajukan oleh orang lain (Admin/Supervisor) = Assign Leave
            if (action == "apply" && Performer is int by && by != request.EmpNumber) action = "assign";

            // penerima sesuai ohrm_email_template
            var performerIsOwner = Performer == request.EmpNumber;
            var toEss = action is "assign" or "approve" or "reject" || (action == "cancel" && !performerIsOwner);
            var toSupervisor = action is "apply" or "assign" || (action == "cancel" && performerIsOwner);

            var recipients = new List<(string Name, string Email)>();
            if (toEss && owner.Value.Email is { } oe && !performerIsOwner) recipients.Add((owner.Value.Name, oe));
            if (toSupervisor)
                foreach (var s in await SupervisorsAsync(request.EmpNumber, ct))
                    if (s.EmpNumber != Performer && s.Email is { } se) recipients.Add((s.Name, se));
            recipients.AddRange(await SubscribersAsync(LeaveSubscriberLists.GetValueOrDefault(action), ct));

            var days = leaves.Where(l => l.LengthDays > 0).Sum(l => l.LengthDays ?? 0);
            var from = leaves.First().Date;
            var to = leaves.Last().Date;
            var performer = Performer is int p ? (await PersonAsync(p, ct))?.Name : null;
            var verb = action switch
            {
                "apply" => "applied for leave", "assign" => "was assigned leave", "approve" => "leave was approved",
                "reject" => "leave was rejected", "cancel" => "leave was cancelled", _ => action,
            };
            var subject = action switch
            {
                "apply" => $"Leave Application: {owner.Value.Name}",
                "assign" => $"Leave Assigned: {owner.Value.Name}",
                "approve" => $"Leave Approved: {owner.Value.Name}",
                "reject" => $"Leave Rejected: {owner.Value.Name}",
                "cancel" => $"Leave Cancelled: {owner.Value.Name}",
                _ => $"Leave: {owner.Value.Name}",
            };
            var body = new StringBuilder()
                .AppendLine($"{owner.Value.Name} {verb}{(performer is null || performerIsOwner ? "" : $" by {performer}")}.")
                .AppendLine()
                .AppendLine($"Leave Type : {request.LeaveType?.Name}")
                .AppendLine($"Date       : {from:yyyy-MM-dd}{(to != from ? $" to {to:yyyy-MM-dd}" : "")}")
                .AppendLine($"Duration   : {days:0.##} day(s)")
                .AppendLine()
                .AppendLine("This is an automated notification from SiPalingHRM.")
                .ToString();
            await EnqueueAsync(recipients, subject, body, ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            log.LogWarning(ex, "Gagal menyiapkan notifikasi cuti {Action} untuk request {RequestId}", action, requestId);
        }
    }

    // ================================================================== timesheet

    public async Task TimesheetAsync(string action, long timesheetId, string? comment, CancellationToken ct = default)
    {
        try
        {
            var ts = await db.Timesheets.AsNoTracking().FirstOrDefaultAsync(t => t.Id == timesheetId, ct);
            if (ts is null) return;
            var owner = await PersonAsync((int)ts.EmpNumber, ct);
            if (owner is null) return;

            var recipients = new List<(string Name, string Email)>();
            if (action == Timesheet.Submitted)
            {
                foreach (var s in await SupervisorsAsync((int)ts.EmpNumber, ct))
                    if (s.EmpNumber != Performer && s.Email is { } se) recipients.Add((s.Name, se));
            }
            else if (owner.Value.Email is { } oe && Performer != ts.EmpNumber)
            {
                recipients.Add((owner.Value.Name, oe));
            }

            var performer = Performer is int p ? (await PersonAsync(p, ct))?.Name : null;
            var subject = $"Timesheet {action}: {owner.Value.Name} ({ts.StartDate:yyyy-MM-dd} - {ts.EndDate:yyyy-MM-dd})";
            var body = new StringBuilder()
                .AppendLine($"Timesheet {owner.Value.Name} for {ts.StartDate:yyyy-MM-dd} - {ts.EndDate:yyyy-MM-dd} is now {action}{(performer is null ? "" : $" ({performer})")}.")
                .AppendLine(string.IsNullOrWhiteSpace(comment) ? "" : $"Comment: {comment.Trim()}")
                .AppendLine()
                .AppendLine("This is an automated notification from SiPalingHRM.")
                .ToString();
            await EnqueueAsync(recipients, subject, body, ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            log.LogWarning(ex, "Gagal menyiapkan notifikasi timesheet {Action} untuk {TimesheetId}", action, timesheetId);
        }
    }

    // ================================================================== recruitment

    public async Task InterviewScheduledAsync(int interviewId, CancellationToken ct = default)
    {
        try
        {
            var i = await db.JobInterviews.AsNoTracking().FirstOrDefaultAsync(x => x.Id == interviewId, ct);
            if (i is null) return;
            var candidate = await db.JobCandidates.AsNoTracking().Where(c => c.Id == i.CandidateId)
                .Select(c => c.FirstName + " " + c.LastName).FirstOrDefaultAsync(ct);
            var vacancy = await (from cv in db.JobCandidateVacancies.AsNoTracking()
                                 join v in db.JobVacancies.AsNoTracking() on cv.VacancyId equals v.Id
                                 where cv.Id == i.CandidateVacancyId
                                 select v.Name).FirstOrDefaultAsync(ct);
            var interviewers = await db.JobInterviewInterviewers.AsNoTracking().Where(x => x.InterviewId == interviewId).Select(x => x.InterviewerEmpNumber).ToListAsync(ct);
            var recipients = new List<(string Name, string Email)>();
            foreach (var e in interviewers)
                if (await PersonAsync(e, ct) is { Email: { } mail } person) recipients.Add((person.Name, mail));

            var subject = $"Interview Scheduled: {candidate} - {vacancy}";
            var body = new StringBuilder()
                .AppendLine($"You have been assigned as an interviewer for {candidate} ({vacancy}).")
                .AppendLine()
                .AppendLine($"Interview : {i.Name}")
                .AppendLine($"Date      : {i.Date:yyyy-MM-dd}{(i.Time is { } t ? $" {t:hh\\:mm}" : "")}")
                .AppendLine(string.IsNullOrWhiteSpace(i.Note) ? "" : $"Note      : {i.Note}")
                .AppendLine()
                .AppendLine("This is an automated notification from SiPalingHRM.")
                .ToString();
            await EnqueueAsync(recipients, subject, body, ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            log.LogWarning(ex, "Gagal menyiapkan notifikasi interview {InterviewId}", interviewId);
        }
    }

    // ================================================================== helpers

    private async Task<(string Name, string? Email)?> PersonAsync(int empNumber, CancellationToken ct)
    {
        var e = await db.Employees.AsNoTracking().Where(x => x.EmpNumber == empNumber && x.PurgedAt == null)
            .Select(x => new { Name = x.FirstName + " " + x.LastName, x.WorkEmail, x.OtherEmail }).FirstOrDefaultAsync(ct);
        if (e is null) return null;
        var mail = !string.IsNullOrWhiteSpace(e.WorkEmail) ? e.WorkEmail : !string.IsNullOrWhiteSpace(e.OtherEmail) ? e.OtherEmail : null;
        return (e.Name, mail?.Trim());
    }

    /// <summary>Atasan langsung (reporting mode direct/indirect) yang masih aktif.</summary>
    private async Task<List<(int EmpNumber, string Name, string? Email)>> SupervisorsAsync(int empNumber, CancellationToken ct)
    {
        var ids = await db.EmpReportTos.AsNoTracking().Where(r => r.SubordinateEmpNumber == empNumber).Select(r => r.SupervisorEmpNumber).Distinct().ToListAsync(ct);
        var list = new List<(int, string, string?)>();
        foreach (var id in ids)
            if (await db.Employees.AnyAsync(e => e.EmpNumber == id && e.TerminationId == null, ct) && await PersonAsync(id, ct) is { } p)
                list.Add((id, p.Name, p.Email));
        return list;
    }

    private async Task<List<(string Name, string Email)>> SubscribersAsync(string? listName, CancellationToken ct)
    {
        if (listName is null) return new();
        return (await db.EmailNotifications.AsNoTracking().Where(n => n.Name == listName && n.IsEnable == 1)
                .SelectMany(n => n.Subscribers).Select(s => new { s.Name, s.Email }).ToListAsync(ct))
            .Select(s => (s.Name, s.Email)).ToList();
    }

    private async Task EnqueueAsync(List<(string Name, string Email)> recipients, string subject, string body, CancellationToken ct)
    {
        var to = recipients.Select(r => r.Email.Trim()).Where(e => e.Length > 0 && System.Net.Mail.MailAddress.TryCreate(e, out _))
            .Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        if (to.Count == 0) return;
        // satu email per penerima agar alamat tidak saling terlihat
        foreach (var address in to)
            db.MailQueue.Add(new MailQueueItem
            {
                ToList = address, Subject = subject.Length > 1000 ? subject[..1000] : subject, Body = body,
                CreatedAt = DateTime.Now, Status = MailQueueItem.Pending, ContentType = "text/plain",
            });
        await db.SaveChangesAsync(ct);
    }
}

/// <summary>Kirim email dari antrian. Dipanggil berkala oleh MailQueueWorker.</summary>
public interface IMailQueueProcessor
{
    /// <returns>Jumlah email yang berhasil terkirim.</returns>
    Task<int> ProcessAsync(int max = 20, CancellationToken ct = default);
}

public class MailQueueProcessor(OrangeHRMContext db, IEmailSender sender, ILogger<MailQueueProcessor> log) : IMailQueueProcessor
{
    public const int MaxAttemptsAgeHours = 24;

    public async Task<int> ProcessAsync(int max = 20, CancellationToken ct = default)
    {
        // Tanpa konfigurasi SMTP, email dibiarkan tetap pending sampai Admin mengisi Email Configuration
        var cfg = await db.EmailConfigurations.AsNoTracking().OrderBy(e => e.Id).FirstOrDefaultAsync(ct);
        if (cfg is null || !string.Equals(cfg.MailType, "smtp", StringComparison.OrdinalIgnoreCase) || string.IsNullOrWhiteSpace(cfg.SmtpHost))
            return 0;

        var items = await db.MailQueue.Where(m => m.Status == MailQueueItem.Pending).OrderBy(m => m.Id).Take(max).ToListAsync(ct);
        var sent = 0;
        foreach (var m in items)
        {
            try
            {
                foreach (var to in m.ToList.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
                    await sender.SendAsync(to, m.Subject ?? "", m.Body, m.ContentType == "text/html", ct);
                m.Status = MailQueueItem.Sent;
                m.SentAt = DateTime.Now;
                sent++;
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                // dicoba lagi pada putaran berikutnya; menyerah setelah 24 jam
                log.LogWarning(ex, "Gagal mengirim email antrian {Id}", m.Id);
                if (m.CreatedAt < DateTime.Now.AddHours(-MaxAttemptsAgeHours)) m.Status = MailQueueItem.Failed;
            }
            await db.SaveChangesAsync(ct);
        }
        return sent;
    }
}

/// <summary>Background worker pengirim email (interval dari konfigurasi Mail:QueueIntervalSeconds, default 60).</summary>
public class MailQueueWorker(IServiceScopeFactory scopes, Microsoft.Extensions.Configuration.IConfiguration config, ILogger<MailQueueWorker> log)
    : Microsoft.Extensions.Hosting.BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var interval = TimeSpan.FromSeconds(Math.Max(10, config.GetValue("Mail:QueueIntervalSeconds", 60)));
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                using var scope = scopes.CreateScope();
                var n = await scope.ServiceProvider.GetRequiredService<IMailQueueProcessor>().ProcessAsync(ct: stoppingToken);
                if (n > 0) log.LogInformation("{Count} email terkirim dari antrian", n);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                log.LogError(ex, "MailQueueWorker gagal");
            }
            try { await Task.Delay(interval, stoppingToken); } catch (OperationCanceledException) { }
        }
    }
}
