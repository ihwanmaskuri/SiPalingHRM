using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using OrangeHRM.Core.Hosting;
using System.Security.Claims;
using OrangeHRM.Core.Services;
using OrangeHRM.Web.Infrastructure;
using OrangeHRM.Web.Models;

namespace OrangeHRM.Web.Controllers;

public class AccountController(IAuthService auth, ILogger<AccountController> logger) : Controller
{
    [AllowAnonymous, HttpGet]
    public IActionResult Login(string? returnUrl = null)
    {
        if (User.Identity?.IsAuthenticated == true) return RedirectToAction("Index", "Home");
        return View(new LoginViewModel { ReturnUrl = returnUrl });
    }

    [AllowAnonymous, HttpPost, ValidateAntiForgeryToken]
    [EnableRateLimiting(HostingExtensions.LoginRateLimitPolicy)]
    public async Task<IActionResult> Login(LoginViewModel model, CancellationToken ct)
    {
        if (!ModelState.IsValid) return View(model);

        var user = await auth.ValidateAsync(model.UserName.Trim(), model.Password, ct);
        if (user is null)
        {
            logger.LogWarning("Login gagal untuk user {UserName}", model.UserName);
            ModelState.AddModelError(string.Empty, "Username atau password salah, atau akun tidak aktif.");
            return View(model);
        }

        var identity = new ClaimsIdentity(AppClaims.From(user), CookieAuthenticationDefaults.AuthenticationScheme);
        var props = new AuthenticationProperties();
        props.Items["roles_checked_utc"] = DateTimeOffset.UtcNow.ToString("O", System.Globalization.CultureInfo.InvariantCulture);
        await HttpContext.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme, new ClaimsPrincipal(identity), props);
        logger.LogInformation("User {UserName} login (role {Role})", user.UserName, user.Role);

        return Url.IsLocalUrl(model.ReturnUrl) ? LocalRedirect(model.ReturnUrl!) : RedirectToAction("Index", "Home");
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Logout()
    {
        await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        return RedirectToAction(nameof(Login));
    }

    [AllowAnonymous]
    public IActionResult AccessDenied() => View();

    /// <summary>Ganti password user yang sedang login (semua role).</summary>
    [HttpGet]
    public async Task<IActionResult> ChangePassword([FromServices] IUserService users, CancellationToken ct)
    {
        ViewBag.PasswordPolicy = await users.GetPasswordPolicyAsync(ct);
        return View(new ChangePasswordViewModel());
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> ChangePassword(ChangePasswordViewModel model, [FromServices] IUserService users, CancellationToken ct)
    {
        if (ModelState.IsValid && User.GetUserId() is int userId)
        {
            try
            {
                await users.ChangePasswordAsync(userId, model.CurrentPassword, model.NewPassword, ct);
                TempData[Alerts.Success] = "Password berhasil diganti.";
                return RedirectToAction("Index", "Home");
            }
            catch (OrangeHRM.Core.BusinessRuleException ex)
            {
                ModelState.AddModelError(string.Empty, ex.Message);
            }
        }
        ViewBag.PasswordPolicy = await users.GetPasswordPolicyAsync(ct);
        return View(new ChangePasswordViewModel());
    }

    /// <summary>Pilih bahasa tampilan (disimpan di cookie selama 1 tahun).</summary>
    [AllowAnonymous, HttpPost, ValidateAntiForgeryToken]
    public IActionResult Language(string code, string? returnUrl)
    {
        Response.Cookies.Append(LanguageMiddleware.CookieName, code ?? string.Empty, new CookieOptions
        {
            HttpOnly = true, Secure = Request.IsHttps, SameSite = SameSiteMode.Lax, MaxAge = TimeSpan.FromDays(365), IsEssential = true,
        });
        return Url.IsLocalUrl(returnUrl) ? LocalRedirect(returnUrl!) : RedirectToAction("Index", "Home");
    }
}
