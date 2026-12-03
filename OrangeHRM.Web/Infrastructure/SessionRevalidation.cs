using System.Globalization;
using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using OrangeHRM.Core.Services;

namespace OrangeHRM.Web.Infrastructure;

/// <summary>
/// Role efektif disimpan di cookie saat login. Agar perubahan (user dinonaktifkan/dihapus,
/// employee diterminasi, bawahan baru => role Supervisor) berlaku tanpa logout, cookie
/// divalidasi ulang ke database setiap <see cref="Interval"/>.
/// </summary>
public static class SessionRevalidation
{
    public static readonly TimeSpan Interval = TimeSpan.FromMinutes(5);
    private const string LastCheckedKey = "roles_checked_utc";

    public static async Task ValidateAsync(CookieValidatePrincipalContext context)
    {
        var props = context.Properties;
        if (props.Items.TryGetValue(LastCheckedKey, out var raw) &&
            DateTimeOffset.TryParse(raw, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var last) &&
            DateTimeOffset.UtcNow - last < Interval)
            return;

        var userId = context.Principal?.GetUserId();
        if (userId is null)
        {
            await RejectAsync(context);
            return;
        }

        var auth = context.HttpContext.RequestServices.GetRequiredService<IAuthService>();
        var user = await auth.RefreshAsync(userId.Value, context.HttpContext.RequestAborted);
        if (user is null)
        {
            await RejectAsync(context);
            return;
        }

        var identity = new ClaimsIdentity(AppClaims.From(user), CookieAuthenticationDefaults.AuthenticationScheme);
        context.ReplacePrincipal(new ClaimsPrincipal(identity));
        props.Items[LastCheckedKey] = DateTimeOffset.UtcNow.ToString("O", CultureInfo.InvariantCulture);
        context.ShouldRenew = true;
    }

    private static async Task RejectAsync(CookieValidatePrincipalContext context)
    {
        context.RejectPrincipal();
        await context.HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
    }
}
