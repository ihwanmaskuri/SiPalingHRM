using Microsoft.AspNetCore.Mvc;
using OrangeHRM.Core.Security;
using OrangeHRM.Core.Services;
using OrangeHRM.Entities;

namespace OrangeHRM.Api.Controllers;

/// <summary>Admin → General Information, Email Configuration/Subscriptions, Localization.</summary>
[ApiController]
[Route("api/admin/settings")]
public class SettingsController(ISettingsService settings, IEmailSender mail) : ControllerBase
{
    public record SubscriberRequest(string Name, string Email);
    public record TestMailRequest(string To);

    [HttpGet("organization"), RequireScreen("viewOrganizationGeneralInformation")]
    public Task<OrganizationInfo> GetOrganization(CancellationToken ct) => settings.GetOrganizationAsync(ct);

    [HttpPut("organization"), RequireScreen(ScreenAccess.Update, "viewOrganizationGeneralInformation")]
    public async Task<IActionResult> SaveOrganization(OrganizationInfo input, CancellationToken ct)
    {
        await settings.SaveOrganizationAsync(input, ct);
        return NoContent();
    }

    /// <summary>Konfigurasi email; password SMTP tidak pernah dikembalikan.</summary>
    [HttpGet("email"), RequireScreen("listMailConfiguration")]
    public async Task<EmailConfiguration> GetEmail(CancellationToken ct)
    {
        var cfg = await settings.GetEmailConfigurationAsync(ct);
        cfg.SmtpPassword = null;
        return cfg;
    }

    /// <summary>SmtpPassword kosong = password lama dipertahankan.</summary>
    [HttpPut("email"), RequireScreen(ScreenAccess.Update, "listMailConfiguration")]
    public async Task<IActionResult> SaveEmail(EmailConfiguration input, CancellationToken ct)
    {
        await settings.SaveEmailConfigurationAsync(input, ct);
        return NoContent();
    }

    [HttpPost("email/test"), RequireScreen(ScreenAccess.Update, "listMailConfiguration")]
    public async Task<IActionResult> SendTest(TestMailRequest req, CancellationToken ct)
    {
        await mail.SendAsync(req.To, "SiPalingHRM - Test Email", "Email percobaan dari SiPalingHRM.", ct: ct);
        return NoContent();
    }

    [HttpGet("notifications"), RequireScreen("viewEmailNotification")]
    public Task<List<EmailNotification>> GetNotifications(CancellationToken ct) => settings.GetNotificationsAsync(ct);

    [HttpPut("notifications/{id:int}/enabled/{enabled:bool}"), RequireScreen(ScreenAccess.Update, "viewEmailNotification")]
    public async Task<IActionResult> SetEnabled(int id, bool enabled, CancellationToken ct)
    {
        await settings.SetNotificationEnabledAsync(id, enabled, ct);
        return NoContent();
    }

    [HttpPost("notifications/{id:int}/subscribers"), RequireScreen("saveSubscriber")]
    public async Task<ActionResult<EmailSubscriber>> AddSubscriber(int id, SubscriberRequest req, CancellationToken ct) =>
        await settings.AddSubscriberAsync(id, req.Name, req.Email, ct);

    [HttpDelete("subscribers/{id:int}"), RequireScreen("saveSubscriber")]
    public async Task<IActionResult> DeleteSubscriber(int id, CancellationToken ct) =>
        await settings.DeleteSubscriberAsync(id, ct) ? NoContent() : NotFound();

    [HttpGet("localization"), RequireScreen("localization")]
    public Task<LocalizationSettings> GetLocalization(CancellationToken ct) => settings.GetLocalizationAsync(ct);

    [HttpPut("localization"), RequireScreen(ScreenAccess.Update, "localization")]
    public async Task<IActionResult> SaveLocalization(LocalizationSettings input, CancellationToken ct)
    {
        await settings.SaveLocalizationAsync(input, ct);
        return NoContent();
    }
}
