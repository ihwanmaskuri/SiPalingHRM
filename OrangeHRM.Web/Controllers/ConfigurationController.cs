using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using OrangeHRM.Core;
using OrangeHRM.Core.Security;
using OrangeHRM.Core.Services;
using OrangeHRM.Entities;
using OrangeHRM.Web.Infrastructure;

namespace OrangeHRM.Web.Controllers;

/// <summary>Admin → Organization General Info, Email Configuration, Email Subscriptions, Localization.</summary>
public class ConfigurationController(ISettingsService settings, IOrganizationService org, IEmailSender mail, UserAccess access) : Controller
{
    // ---------------- General Information ----------------
    [RequireScreen("viewOrganizationGeneralInformation")]
    public async Task<IActionResult> General(CancellationToken ct)
    {
        await LoadGeneralLookupsAsync(ct);
        return View(await settings.GetOrganizationAsync(ct));
    }

    [HttpPost, ValidateAntiForgeryToken, RequireScreen(ScreenAccess.Update, "viewOrganizationGeneralInformation")]
    public async Task<IActionResult> General(OrganizationInfo input, CancellationToken ct)
    {
        if (ModelState.IsValid)
        {
            try
            {
                await settings.SaveOrganizationAsync(input, ct);
                TempData[Alerts.Success] = "Informasi organisasi disimpan.";
                return RedirectToAction(nameof(General));
            }
            catch (BusinessRuleException ex)
            {
                ModelState.AddModelError(string.Empty, ex.Message);
            }
        }
        await LoadGeneralLookupsAsync(ct);
        return View(input);
    }

    // ---------------- Email Configuration ----------------
    [RequireScreen("listMailConfiguration")]
    public async Task<IActionResult> Email(CancellationToken ct)
    {
        var cfg = await settings.GetEmailConfigurationAsync(ct);
        ViewBag.HasPassword = !string.IsNullOrEmpty(cfg.SmtpPassword);
        cfg.SmtpPassword = null; // tidak pernah dikirim ke browser
        return View(cfg);
    }

    [HttpPost, ValidateAntiForgeryToken, RequireScreen(ScreenAccess.Update, "listMailConfiguration")]
    public async Task<IActionResult> Email(EmailConfiguration input, string? testEmail, CancellationToken ct)
    {
        await settings.SaveEmailConfigurationAsync(input, ct); // error -> BusinessRuleExceptionFilter
        var msg = "Konfigurasi email disimpan.";
        if (!string.IsNullOrWhiteSpace(testEmail))
        {
            await mail.SendAsync(testEmail.Trim(), "SiPalingHRM - Test Email",
                $"Email percobaan dari SiPalingHRM ({DateTime.Now:yyyy-MM-dd HH:mm}). Konfigurasi email berfungsi.", ct: ct);
            msg += $" Email percobaan terkirim ke {testEmail.Trim()}.";
        }
        TempData[Alerts.Success] = msg;
        return RedirectToAction(nameof(Email));
    }

    // ---------------- Email Subscriptions ----------------
    [RequireScreen("viewEmailNotification")]
    public async Task<IActionResult> Subscriptions(CancellationToken ct)
    {
        ViewBag.CanSave = await access.CanAsync("saveSubscriber") || await access.CanAsync("viewEmailNotification", ScreenAccess.Update);
        return View(await settings.GetNotificationsAsync(ct));
    }

    [HttpPost, ValidateAntiForgeryToken, RequireScreen(ScreenAccess.Update, "viewEmailNotification")]
    public async Task<IActionResult> ToggleNotification(int id, bool enabled, CancellationToken ct)
    {
        await settings.SetNotificationEnabledAsync(id, enabled, ct);
        TempData[Alerts.Success] = enabled ? "Notifikasi diaktifkan." : "Notifikasi dinonaktifkan.";
        return RedirectToAction(nameof(Subscriptions));
    }

    [HttpPost, ValidateAntiForgeryToken, RequireScreen("saveSubscriber")]
    public async Task<IActionResult> AddSubscriber(int notificationId, string name, string email, CancellationToken ct)
    {
        var sub = await settings.AddSubscriberAsync(notificationId, name, email, ct);
        TempData[Alerts.Success] = $"{sub.Email} ditambahkan.";
        return RedirectToAction(nameof(Subscriptions));
    }

    [HttpPost, ValidateAntiForgeryToken, RequireScreen("saveSubscriber")]
    public async Task<IActionResult> DeleteSubscriber(int id, CancellationToken ct)
    {
        if (!await settings.DeleteSubscriberAsync(id, ct)) return NotFound();
        TempData[Alerts.Success] = "Subscriber dihapus.";
        return RedirectToAction(nameof(Subscriptions));
    }

    // ---------------- Localization ----------------
    [RequireScreen("localization")]
    public async Task<IActionResult> Localization(CancellationToken ct)
    {
        var current = await settings.GetLocalizationAsync(ct);
        ViewBag.Languages = new SelectList(await settings.GetAvailableLanguagesAsync(ct), nameof(I18nLanguage.Code), nameof(I18nLanguage.Name), current.Language);
        ViewBag.DateFormats = new SelectList(DateFormats.PhpOptions.Select(f => new { Value = f, Text = $"{f}  ({DateFormats.Sample(f)})" }),
            "Value", "Text", current.DateFormat);
        return View(current);
    }

    [HttpPost, ValidateAntiForgeryToken, RequireScreen(ScreenAccess.Update, "localization")]
    public async Task<IActionResult> Localization(string language, string dateFormat, bool useBrowserLanguage, CancellationToken ct)
    {
        await settings.SaveLocalizationAsync(new LocalizationSettings(language, dateFormat, useBrowserLanguage), ct);
        TempData[Alerts.Success] = "Pengaturan localization disimpan.";
        return RedirectToAction(nameof(Localization));
    }

    private async Task LoadGeneralLookupsAsync(CancellationToken ct)
    {
        ViewBag.EmployeeCount = await settings.CountActiveEmployeesAsync(ct);
        ViewBag.Countries = new SelectList(await org.GetCountriesAsync(ct), nameof(Country.Code), nameof(Country.DisplayName));
        ViewBag.CanEdit = await access.CanAsync("viewOrganizationGeneralInformation", ScreenAccess.Update);
    }
}
