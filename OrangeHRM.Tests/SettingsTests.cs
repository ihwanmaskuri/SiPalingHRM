using Microsoft.Extensions.Caching.Memory;
using OrangeHRM.Core;
using OrangeHRM.Core.Services;
using OrangeHRM.Entities;

namespace OrangeHRM.Tests;

public class SettingsTests
{
    [Theory]
    [InlineData("Y-m-d", "2026-12-31")]
    [InlineData("d/m/Y", "31/12/2026")]
    [InlineData("m-d-Y", "12-31-2026")]
    [InlineData("d M Y", "31 Dec 2026")]
    [InlineData("D, d M Y", "Thu, 31 Dec 2026")]
    public void DateFormat_PhpToDotNet(string php, string expected) => Assert.Equal(expected, DateFormats.Sample(php));

    private static (SettingsService svc, ConfigService cfg, OrangeHRM.Data.OrangeHRMContext db) Create()
    {
        var db = TestDb.Create();
        db.I18nLanguages.Add(new I18nLanguage { Id = 1, Name = "English (United States)", Code = "en_US", Enabled = 1, Added = 1 });
        db.I18nLanguages.Add(new I18nLanguage { Id = 2, Name = "Bahasa Indonesia", Code = "id_ID", Enabled = 1, Added = 0 });
        db.EmailNotifications.Add(new EmailNotification { Id = 1, Name = "Leave Applications", IsEnable = 0 });
        db.SaveChanges();
        var cfg = new ConfigService(db, new MemoryCache(new MemoryCacheOptions()));
        return (new SettingsService(db, cfg), cfg, db);
    }

    [Fact]
    public async Task Localization_SaveAndApplyDateFormat()
    {
        var (svc, cfg, db) = Create();
        await using var _ = db;

        Assert.Equal("yyyy-MM-dd", await cfg.GetDateFormatAsync()); // default
        await svc.SaveLocalizationAsync(new LocalizationSettings("en_US", "d/m/Y", true));
        Assert.Equal("dd/MM/yyyy", await cfg.GetDateFormatAsync());
        Assert.True((await svc.GetLocalizationAsync()).UseBrowserLanguage);

        await Assert.ThrowsAsync<BusinessRuleException>(() => svc.SaveLocalizationAsync(new LocalizationSettings("id_ID", "Y-m-d", false))); // belum "added"
        await Assert.ThrowsAsync<BusinessRuleException>(() => svc.SaveLocalizationAsync(new LocalizationSettings("en_US", "x", false)));
        Assert.Equal("31/12/2026", new AppFormat(cfg).Date(new DateTime(2026, 12, 31)));
    }

    [Fact]
    public async Task EmailConfiguration_ValidatesAndKeepsPassword()
    {
        var (svc, _, db) = Create();
        await using var __ = db;

        await Assert.ThrowsAsync<BusinessRuleException>(() => svc.SaveEmailConfigurationAsync(
            new EmailConfiguration { MailType = "smtp", SentAs = "bukan-email", SmtpHost = "smtp.x", SmtpPort = 587 }));
        await Assert.ThrowsAsync<BusinessRuleException>(() => svc.SaveEmailConfigurationAsync(
            new EmailConfiguration { MailType = "smtp", SentAs = "hr@x.id", SmtpHost = "smtp.x", SmtpPort = 0 }));

        await svc.SaveEmailConfigurationAsync(new EmailConfiguration
        {
            MailType = "smtp", SentAs = "hr@x.id", SmtpHost = "smtp.x", SmtpPort = 587,
            SmtpAuthType = "login", SmtpSecurityType = "tls", SmtpUsername = "hr", SmtpPassword = "rahasia",
        });
        // Simpan ulang tanpa password -> password lama tetap
        await svc.SaveEmailConfigurationAsync(new EmailConfiguration
        {
            MailType = "smtp", SentAs = "hr@x.id", SmtpHost = "smtp.y", SmtpPort = 465,
            SmtpAuthType = "login", SmtpSecurityType = "ssl", SmtpUsername = "hr",
        });
        var cfg = await svc.GetEmailConfigurationAsync();
        Assert.Equal("smtp.y", cfg.SmtpHost);
        Assert.Equal("rahasia", cfg.SmtpPassword);
        Assert.Single(db.EmailConfigurations);
    }

    [Fact]
    public async Task Subscribers_AddToggleDelete()
    {
        var (svc, _, db) = Create();
        await using var __ = db;

        var sub = await svc.AddSubscriberAsync(1, "HR Manager", "hr@x.id");
        await Assert.ThrowsAsync<BusinessRuleException>(() => svc.AddSubscriberAsync(1, "Lagi", "hr@x.id"));
        await svc.SetNotificationEnabledAsync(1, true);

        var list = await svc.GetNotificationsAsync();
        Assert.Equal(1, list[0].IsEnable);
        Assert.Single(list[0].Subscribers);
        Assert.True(await svc.DeleteSubscriberAsync(sub.Id));
    }
}
