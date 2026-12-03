using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using OrangeHRM.Core.Hosting;
using OrangeHRM.Api.Infrastructure;
using OrangeHRM.Core.Services;

namespace OrangeHRM.Api.Controllers;

[ApiController]
[Route("api/auth")]
public class AuthController(IAuthService auth, JwtTokenService tokens) : ControllerBase
{
    public record LoginRequest([Required] string UserName, [Required] string Password);
    public record LoginResponse(string AccessToken, DateTime ExpiresUtc, string UserName, string Role, IReadOnlyList<string> Roles, int? EmpNumber);

    /// <summary>Login dengan akun ohrm_user, menghasilkan JWT Bearer token.</summary>
    [AllowAnonymous, HttpPost("login"), EnableRateLimiting(HostingExtensions.LoginRateLimitPolicy)]
    public async Task<ActionResult<LoginResponse>> Login(LoginRequest request, CancellationToken ct)
    {
        var user = await auth.ValidateAsync(request.UserName.Trim(), request.Password, ct);
        if (user is null) return Unauthorized(new ProblemDetails { Title = "Invalid credentials", Status = 401 });

        var (token, expires) = tokens.Create(user);
        return new LoginResponse(token, expires, user.UserName, user.Role, user.Roles, user.EmpNumber);
    }
}
