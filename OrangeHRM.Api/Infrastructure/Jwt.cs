using System.Security.Claims;
using System.Text;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using OrangeHRM.Core.Models;

namespace OrangeHRM.Api.Infrastructure;

public class JwtOptions
{
    public string Issuer { get; set; } = "SiPalingHRM";
    public string Audience { get; set; } = "SiPalingHRM.Api";
    public string Key { get; set; } = string.Empty;
    public int ExpiryMinutes { get; set; } = 60;
}

public class JwtTokenService(JwtOptions options)
{
    public const string EmpNumberClaim = "emp_number";

    public (string token, DateTime expiresUtc) Create(AuthenticatedUser user)
    {
        var expires = DateTime.UtcNow.AddMinutes(options.ExpiryMinutes);
        var claims = new List<Claim>
        {
            new(JwtRegisteredClaimNames.Sub, user.UserId.ToString()),
            new(ClaimTypes.NameIdentifier, user.UserId.ToString()),
            new(ClaimTypes.Name, user.UserName),
        };
        claims.AddRange(user.Roles.Select(r => new Claim(ClaimTypes.Role, r)));
        if (user.EmpNumber.HasValue) claims.Add(new Claim(EmpNumberClaim, user.EmpNumber.Value.ToString()));

        var descriptor = new SecurityTokenDescriptor
        {
            Issuer = options.Issuer,
            Audience = options.Audience,
            Subject = new ClaimsIdentity(claims),
            Expires = expires,
            SigningCredentials = new SigningCredentials(
                new SymmetricSecurityKey(Encoding.UTF8.GetBytes(options.Key)), SecurityAlgorithms.HmacSha256),
        };
        return (new JsonWebTokenHandler().CreateToken(descriptor), expires);
    }
}

public static class ClaimsPrincipalExtensions
{
    public static int? GetEmpNumber(this ClaimsPrincipal user) =>
        int.TryParse(user.FindFirstValue(JwtTokenService.EmpNumberClaim), out var n) ? n : null;

    public static int? GetUserId(this ClaimsPrincipal user) =>
        int.TryParse(user.FindFirstValue(ClaimTypes.NameIdentifier), out var n) ? n : null;

    public static bool IsAdmin(this ClaimsPrincipal user) => user.IsInRole("Admin");

    public static bool IsSupervisor(this ClaimsPrincipal user) => user.IsInRole("Supervisor");

    public static IReadOnlyList<string> GetRoles(this ClaimsPrincipal user) =>
        user.FindAll(ClaimTypes.Role).Select(c => c.Value).ToList();
}
