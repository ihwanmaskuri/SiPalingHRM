using Microsoft.EntityFrameworkCore;
using OrangeHRM.Data;
using OrangeHRM.Entities;

namespace OrangeHRM.Core.Services;

public record LocalizationSettings(string Language, string DateFormat, bool UseBrowserLanguage);

/// <summary>Admin → Organization General Info, Email Configuration/Subscriptions, Localization.</summary>
public interface ISettingsService
{
    Task<OrganizationInfo> GetOrganizationAsync(CancellationToken ct = default);
    Task<int> CountActiveEmployeesAsync(CancellationToken ct = default);
    Task SaveOrganizationAsync(OrganizationInfo input, CancellationToken ct = default);

    Task<EmailConfiguration> GetEmailConfigurationAsync(CancellationToken ct = default);
    /// <summary>Password SMTP kosong = tidak diubah.</summary>
    Task SaveEmailConfigurationAsync(EmailConfiguration input, CancellationToken ct = default);

    Task<List<EmailNotification>> GetNotificationsAsync(CancellationToken ct = default);
    Task SetNotificationEnabledAsync(int notificationId, bool enabled, CancellationToken ct = default);
    Task<EmailSubscriber> AddSubscriberAsync(int notificationId, string name, string email, CancellationToken ct = default);
    Task<bool> DeleteSubscriberAsync(int subscriberId, CancellationToken ct = default);

    Task<LocalizationSettings> GetLocalizationAsync(CancellationToken ct = default);
    Task<List<I18nLanguage>> GetAvailableLanguagesAsync(CancellationToken ct = default);
    Task SaveLocalizationAsync(LocalizationSettings settings, CancellationToken ct = default);
}

public class SettingsService(OrangeHRMContext db, IConfigService config) : ISettingsService
{
    public static readonly string[] MailTypes = { "smtp", "sendmail" };
    public static readonly string[] AuthTypes = { "none", "login" };
    public static readonly string[] SecurityTypes = { "none", "ssl", "tls" };

    // ---------------- Organization ----------------
    public async Task<OrganizationInfo> GetOrganizationAsync(CancellationToken ct = default) =>
        await db.OrganizationInfos.AsNoTracking().OrderBy(o => o.Id).FirstOrDefaultAsync(ct) ?? new OrganizationInfo();

    public Task<int> CountActiveEmployeesAsync(CancellationToken ct = default) =>
        db.Employees.CountAsync(e => e.PurgedAt == null && e.TerminationId == null, ct);

    public async Task SaveOrganizationAsync(OrganizationInfo input, CancellationToken ct = default)
    {
        var name = input.Name.Trim();
        if (name.Length == 0) throw new BusinessRuleException("Organization Name wajib diisi.");

        var org = await db.OrganizationInfos.OrderBy(o => o.Id).FirstOrDefaultAsync(ct);
        if (org is null)
        {
            org = new OrganizationInfo();
            db.OrganizationInfos.Add(org);
        }
        org.Name = name;
        org.TaxId = Clean(input.TaxId);
        org.RegistrationNumber = Clean(input.RegistrationNumber);
        org.Phone = Clean(input.Phone);
        org.Fax = Clean(input.Fax);
        org.Email = Clean(input.Email);
        org.Country = Clean(input.Country);
        org.Province = Clean(input.Province);
        org.City = Clean(input.City);
        org.ZipCode = Clean(input.ZipCode);
        org.Street1 = Clean(input.Street1);
        org.Street2 = Clean(input.Street2);
        org.Note = Clean(input.Note);
        await db.SaveChangesAsync(ct);
    }

    // ---------------- Email configuration ----------------
    public async Task<EmailConfiguration> GetEmailConfigurationAsync(CancellationToken ct = default) =>
        await db.EmailConfigurations.AsNoTracking().OrderBy(e => e.Id).FirstOrDefaultAsync(ct)
        ?? new EmailConfiguration { MailType = "smtp", SmtpPort = 587, SmtpAuthType = "login", SmtpSecurityType = "tls" };

    public async Task SaveEmailConfigurationAsync(EmailConfiguration input, CancellationToken ct = default)
    {
        var mailType = (input.MailType ?? "smtp").ToLowerInvariant();
        if (!MailTypes.Contains(mailType)) throw new BusinessRuleException("Mail type tidak valid.");
        if (string.IsNullOrWhiteSpace(input.SentAs) || !new System.ComponentModel.DataAnnotations.EmailAddressAttribute().IsValid(input.SentAs.Trim()))
            throw new BusinessRuleException("Mail Sent As harus alamat email yang valid.");

        var auth = (input.SmtpAuthType ?? "none").ToLowerInvariant();
        var security = (input.SmtpSecurityType ?? "none").ToLowerInvariant();
        if (mailType == "smtp")
        {
            if (string.IsNullOrWhiteSpace(input.SmtpHost)) throw new BusinessRuleException("SMTP Host wajib diisi.");
            if (input.SmtpPort is null or < 1 or > 65535) throw new BusinessRuleException("SMTP Port tidak valid.");
            if (!AuthTypes.Contains(auth) || !SecurityTypes.Contains(security)) throw new BusinessRuleException("Pengaturan SMTP tidak valid.");
            if (auth == "login" && string.IsNullOrWhiteSpace(input.SmtpUsername)) throw new BusinessRuleException("SMTP User wajib diisi bila memakai autentikasi.");
        }

        var cfg = await db.EmailConfigurations.OrderBy(e => e.Id).FirstOrDefaultAsync(ct);
        if (cfg is null)
        {
            cfg = new EmailConfiguration();
            db.EmailConfigurations.Add(cfg);
        }
        cfg.MailType = mailType;
        cfg.SentAs = input.SentAs.Trim();
        cfg.SmtpHost = Clean(input.SmtpHost);
        cfg.SmtpPort = input.SmtpPort;
        cfg.SmtpUsername = Clean(input.SmtpUsername);
        cfg.SmtpAuthType = auth;
        cfg.SmtpSecurityType = security;
        if (!string.IsNullOrEmpty(input.SmtpPassword)) cfg.SmtpPassword = input.SmtpPassword;
        if (auth == "none") { cfg.SmtpUsername = null; cfg.SmtpPassword = null; }
        await db.SaveChangesAsync(ct);
    }

    // ---------------- Email subscriptions ----------------
    public Task<List<EmailNotification>> GetNotificationsAsync(CancellationToken ct = default) =>
        db.EmailNotifications.AsNoTracking().Include(n => n.Subscribers).OrderBy(n => n.Id).ToListAsync(ct);

    public async Task SetNotificationEnabledAsync(int notificationId, bool enabled, CancellationToken ct = default)
    {
        var n = await db.EmailNotifications.FirstOrDefaultAsync(x => x.Id == notificationId, ct)
                ?? throw new BusinessRuleException("Notifikasi tidak ditemukan.");
        n.IsEnable = enabled ? 1 : 0;
        await db.SaveChangesAsync(ct);
    }

    public async Task<EmailSubscriber> AddSubscriberAsync(int notificationId, string name, string email, CancellationToken ct = default)
    {
        var n = Clean(name) ?? throw new BusinessRuleException("Nama subscriber wajib diisi.");
        var e = Clean(email) ?? throw new BusinessRuleException("Email subscriber wajib diisi.");
        if (!new System.ComponentModel.DataAnnotations.EmailAddressAttribute().IsValid(e)) throw new BusinessRuleException("Email tidak valid.");
        if (!await db.EmailNotifications.AnyAsync(x => x.Id == notificationId, ct)) throw new BusinessRuleException("Notifikasi tidak ditemukan.");
        if (await db.EmailSubscribers.AnyAsync(s => s.NotificationId == notificationId && s.Email == e, ct))
            throw new BusinessRuleException($"{e} sudah terdaftar pada notifikasi ini.");

        var sub = new EmailSubscriber { NotificationId = notificationId, Name = n, Email = e };
        db.EmailSubscribers.Add(sub);
        await db.SaveChangesAsync(ct);
        return sub;
    }

    public async Task<bool> DeleteSubscriberAsync(int subscriberId, CancellationToken ct = default)
    {
        var sub = await db.EmailSubscribers.FirstOrDefaultAsync(s => s.Id == subscriberId, ct);
        if (sub is null) return false;
        db.EmailSubscribers.Remove(sub);
        await db.SaveChangesAsync(ct);
        return true;
    }

    // ---------------- Localization ----------------
    public async Task<LocalizationSettings> GetLocalizationAsync(CancellationToken ct = default) => new(
        await config.GetAsync(ConfigService.DefaultLanguageKey, ct) ?? "en_US",
        await config.GetAsync(ConfigService.DateFormatKey, ct) ?? "Y-m-d",
        string.Equals(await config.GetAsync(ConfigService.UseBrowserLanguageKey, ct), "Yes", StringComparison.OrdinalIgnoreCase));

    public Task<List<I18nLanguage>> GetAvailableLanguagesAsync(CancellationToken ct = default) =>
        db.I18nLanguages.AsNoTracking()
            .Where(l => l.Enabled == 1 && (l.Added == 1 || db.I18nTranslates.Any(t => t.LanguageId == l.Id)))
            .OrderBy(l => l.Name).ToListAsync(ct);

    public async Task SaveLocalizationAsync(LocalizationSettings settings, CancellationToken ct = default)
    {
        if (!DateFormats.PhpOptions.Contains(settings.DateFormat)) throw new BusinessRuleException("Format tanggal tidak didukung.");
        var language = await db.I18nLanguages.FirstOrDefaultAsync(l => l.Code == settings.Language && l.Enabled == 1
                           && (l.Added == 1 || db.I18nTranslates.Any(t => t.LanguageId == l.Id)), ct)
                       ?? throw new BusinessRuleException("Bahasa tidak tersedia.");
        if (language.Added != 1)
        {
            language.Added = 1;   // sama seperti "Add Language" di OrangeHRM
            language.ModifiedAt = DateTime.Now;
            await db.SaveChangesAsync(ct);
        }

        await config.SetAsync(ConfigService.DefaultLanguageKey, settings.Language, ct);
        await config.SetAsync(ConfigService.DateFormatKey, settings.DateFormat, ct);
        await config.SetAsync(ConfigService.UseBrowserLanguageKey, settings.UseBrowserLanguage ? "Yes" : "No", ct);
        TranslationService.ResetCache();
    }

    private static string? Clean(string? s) => string.IsNullOrWhiteSpace(s) ? null : s.Trim();
}
