using System.Text.Json;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.AspNetCore.RateLimiting;
using OrangeHRM.Core.Hosting;
using OrangeHRM.Core.Security;
using OrangeHRM.Core.Services;
using OrangeHRM.Web.Infrastructure;

namespace OrangeHRM.Web.Controllers;

/// <summary>
/// Maintenance (Admin): purge past employee, purge kandidat per vacancy, unduh data pribadi employee (Access Records).
/// Seperti OrangeHRM, setiap sesi maintenance wajib konfirmasi ulang password (berlaku 15 menit).
/// </summary>
[RequireScreen("viewMaintenanceModule")]
public class MaintenanceController(IMaintenanceService maintenance, IRecruitmentService recruitment, IEmployeeService employees,
    IAuthService auth, IDataProtectionProvider protection, UserAccess access) : Controller
{
    private const string CookieName = "ohrm.maint";
    private static readonly TimeSpan Validity = TimeSpan.FromMinutes(15);
    private IDataProtector Protector => protection.CreateProtector("OrangeHRM.Maintenance.v1");

    // ------------------------------------------------------------------ verifikasi password

    [HttpGet]
    public IActionResult Verify(string? returnUrl) => View(model: returnUrl);

    [HttpPost, ValidateAntiForgeryToken, EnableRateLimiting(HostingExtensions.LoginRateLimitPolicy)]
    public async Task<IActionResult> Verify(string password, string? returnUrl, CancellationToken ct)
    {
        var user = User.Identity?.Name is { } name ? await auth.ValidateAsync(name, password ?? "", ct) : null;
        if (user is null || user.UserId != access.UserId)
        {
            TempData[Alerts.Error] = "Password salah.";
            return RedirectToAction(nameof(Verify), new { returnUrl });
        }
        Response.Cookies.Append(CookieName, Protector.Protect($"{access.UserId}|{DateTime.UtcNow.Add(Validity):O}"), new CookieOptions
        {
            HttpOnly = true, Secure = Request.IsHttps, SameSite = SameSiteMode.Strict, Path = "/Maintenance", MaxAge = Validity,
        });
        return Url.IsLocalUrl(returnUrl) ? Redirect(returnUrl!) : RedirectToAction(nameof(Index));
    }

    private bool Verified()
    {
        if (!Request.Cookies.TryGetValue(CookieName, out var raw)) return false;
        try
        {
            var parts = Protector.Unprotect(raw).Split('|');
            return parts.Length == 2 && int.TryParse(parts[0], out var uid) && uid == access.UserId
                   && DateTime.TryParse(parts[1], null, System.Globalization.DateTimeStyles.RoundtripKind, out var exp) && exp > DateTime.UtcNow;
        }
        catch (System.Security.Cryptography.CryptographicException)
        {
            return false;
        }
    }

    private IActionResult Reauth() => RedirectToAction(nameof(Verify), new { returnUrl = Request.Path + Request.QueryString });

    // ------------------------------------------------------------------ halaman

    public IActionResult Index() => RedirectToAction(nameof(PurgeEmployee));

    [RequireScreen("purgeEmployee")]
    public async Task<IActionResult> PurgeEmployee(string? name, CancellationToken ct)
    {
        if (!Verified()) return Reauth();
        ViewBag.Name = name;
        return View(await maintenance.GetPurgeableEmployeesAsync(name, ct));
    }

    [HttpPost, ValidateAntiForgeryToken, RequireScreen(ScreenAccess.Delete, "purgeEmployee")]
    public async Task<IActionResult> PurgeEmployee(int empNumber, CancellationToken ct)
    {
        if (!Verified()) return Reauth();
        await maintenance.PurgeEmployeeAsync(empNumber, ct);
        TempData[Alerts.Success] = "Data employee berhasil di-purge.";
        return RedirectToAction(nameof(PurgeEmployee));
    }

    [RequireScreen("purgeCandidateData")]
    public async Task<IActionResult> PurgeCandidates(int? vacancyId, CancellationToken ct)
    {
        if (!Verified()) return Reauth();
        ViewBag.Vacancies = new SelectList((await recruitment.GetVacanciesAsync(ct: ct)).Select(v => new { v.Id, Name = v.Name + (v.Status ? "" : " (Closed)") }), "Id", "Name", vacancyId);
        ViewBag.VacancyId = vacancyId;
        return View(vacancyId is int v ? await recruitment.SearchCandidatesAsync(new CandidateSearch { VacancyId = v }, null, ct) : new List<CandidateListItem>());
    }

    [HttpPost, ValidateAntiForgeryToken, RequireScreen("purgeCandidateData")]
    public async Task<IActionResult> PurgeCandidates(int vacancyId, CancellationToken ct)
    {
        if (!Verified()) return Reauth();
        TempData[Alerts.Success] = $"{await maintenance.PurgeCandidatesAsync(vacancyId, ct)} kandidat di-purge.";
        return RedirectToAction(nameof(PurgeCandidates), new { vacancyId });
    }

    [RequireScreen("accessEmployeeData")]
    public async Task<IActionResult> AccessRecords(CancellationToken ct)
    {
        if (!Verified()) return Reauth();
        ViewBag.Employees = new SelectList((await employees.GetAllAsync(includePast: true, ct: ct)).Select(e => new { e.EmpNumber, Name = $"{e.FullName} ({e.EmployeeId})" }), "EmpNumber", "Name");
        return View();
    }

    [HttpPost, ValidateAntiForgeryToken, RequireScreen("accessEmployeeData")]
    public async Task<IActionResult> AccessRecords(int empNumber, CancellationToken ct)
    {
        if (!Verified()) return Reauth();
        var data = await maintenance.ExportEmployeeDataAsync(empNumber, ct);
        var json = JsonSerializer.SerializeToUtf8Bytes(data, new JsonSerializerOptions { WriteIndented = true, PropertyNamingPolicy = JsonNamingPolicy.CamelCase });
        return File(json, "application/json", $"employee-{empNumber}-personal-data.json");
    }
}
