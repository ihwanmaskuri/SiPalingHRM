using System.Security.Claims;
using OrangeHRM.Core.Models;

namespace OrangeHRM.Web.Infrastructure;

public static class AppClaims
{
    public const string EmpNumber = "emp_number";
    public const string DisplayName = "display_name";
    public const string AdminRole = "Admin";

    public static List<Claim> From(AuthenticatedUser user)
    {
        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, user.UserId.ToString()),
            new(ClaimTypes.Name, user.UserName),
            new(ClaimTypes.Role, user.Role),
            new(DisplayName, user.DisplayName),
        };
        if (user.EmpNumber.HasValue) claims.Add(new Claim(EmpNumber, user.EmpNumber.Value.ToString()));
        return claims;
    }
}

public static class ClaimsPrincipalExtensions
{
    public static int? GetEmpNumber(this ClaimsPrincipal user) =>
        int.TryParse(user.FindFirstValue(AppClaims.EmpNumber), out var n) ? n : null;

    public static int? GetUserId(this ClaimsPrincipal user) =>
        int.TryParse(user.FindFirstValue(ClaimTypes.NameIdentifier), out var n) ? n : null;

    public static string GetDisplayName(this ClaimsPrincipal user) =>
        user.FindFirstValue(AppClaims.DisplayName) ?? user.Identity?.Name ?? "User";

    public static bool IsAdmin(this ClaimsPrincipal user) => user.IsInRole(AppClaims.AdminRole);
}
