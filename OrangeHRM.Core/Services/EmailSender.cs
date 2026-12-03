using System.Net;
using System.Net.Mail;
using OrangeHRM.Data;
using Microsoft.EntityFrameworkCore;

namespace OrangeHRM.Core.Services;

/// <summary>Kirim email memakai konfigurasi ohrm_email_configuration (mode SMTP).</summary>
public interface IEmailSender
{
    Task SendAsync(string to, string subject, string body, bool isHtml = false, CancellationToken ct = default);
}

public class SmtpEmailSender(OrangeHRMContext db) : IEmailSender
{
    public async Task SendAsync(string to, string subject, string body, bool isHtml = false, CancellationToken ct = default)
    {
        var cfg = await db.EmailConfigurations.AsNoTracking().OrderBy(e => e.Id).FirstOrDefaultAsync(ct)
                  ?? throw new BusinessRuleException("Email belum dikonfigurasi (Admin → Configuration → Email Configuration).");
        if (!string.Equals(cfg.MailType, "smtp", StringComparison.OrdinalIgnoreCase))
            throw new BusinessRuleException("Mode 'sendmail' tidak didukung di server .NET/Windows. Gunakan SMTP.");
        if (string.IsNullOrWhiteSpace(cfg.SmtpHost) || cfg.SmtpPort is null)
            throw new BusinessRuleException("SMTP Host/Port belum diisi.");

        using var message = new MailMessage(cfg.SentAs, to, subject, body) { IsBodyHtml = isHtml };
        using var client = new SmtpClient(cfg.SmtpHost, cfg.SmtpPort.Value)
        {
            // SmtpClient mendukung STARTTLS; untuk "ssl" (implicit TLS, port 465) server harus juga menerima STARTTLS.
            EnableSsl = !string.Equals(cfg.SmtpSecurityType, "none", StringComparison.OrdinalIgnoreCase),
            DeliveryMethod = SmtpDeliveryMethod.Network,
            Timeout = 20_000,
        };
        if (string.Equals(cfg.SmtpAuthType, "login", StringComparison.OrdinalIgnoreCase))
            client.Credentials = new NetworkCredential(cfg.SmtpUsername, cfg.SmtpPassword);

        try
        {
            await client.SendMailAsync(message, ct);
        }
        catch (SmtpException ex)
        {
            throw new BusinessRuleException("Gagal mengirim email: " + ex.Message);
        }
    }
}
