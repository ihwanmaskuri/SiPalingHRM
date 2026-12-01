using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.Options;

namespace OrangeHRM.Core.Security;

/// <summary>
/// Wajibkan akses ke salah satu screen OrangeHRM (ohrm_screen.action_url), mis.
/// <c>[RequireScreen("viewLeaveList", "viewMyLeaveList")]</c> atau
/// <c>[RequireScreen(ScreenAccess.Create, "saveJobTitle")]</c>.
/// Hak akses dibaca dari ohrm_user_role_screen sesuai role efektif user (claim Role).
/// </summary>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method, AllowMultiple = true, Inherited = true)]
public sealed class RequireScreenAttribute : AuthorizeAttribute
{
    public const string PolicyPrefix = "screen:";

    public RequireScreenAttribute(params string[] actionUrls) : this(ScreenAccess.Read, actionUrls) { }

    public RequireScreenAttribute(ScreenAccess access, params string[] actionUrls)
    {
        if (actionUrls.Length == 0) throw new ArgumentException("Minimal satu action_url.", nameof(actionUrls));
        Policy = $"{PolicyPrefix}{(int)access}:{string.Join('|', actionUrls)}";
    }
}

/// <summary>Terpenuhi bila user punya akses <see cref="Access"/> ke SALAH SATU screen.</summary>
public sealed record ScreenRequirement(ScreenAccess Access, IReadOnlyList<string> ActionUrls) : IAuthorizationRequirement;

public sealed class ScreenAuthorizationHandler(IPermissionService permissions) : AuthorizationHandler<ScreenRequirement>
{
    protected override async Task HandleRequirementAsync(AuthorizationHandlerContext context, ScreenRequirement requirement)
    {
        if (context.User.Identity?.IsAuthenticated != true) return;
        var roles = context.User.FindAll(ClaimTypes.Role).Select(c => c.Value).ToList();
        if (roles.Count == 0) return;

        foreach (var url in requirement.ActionUrls)
        {
            if (await permissions.CanAccessScreenAsync(roles, url, requirement.Access))
            {
                context.Succeed(requirement);
                return;
            }
        }
    }
}

/// <summary>Membuat policy "screen:{access}:{url1|url2}" secara dinamis.</summary>
public sealed class ScreenPolicyProvider(IOptions<AuthorizationOptions> options) : IAuthorizationPolicyProvider
{
    private readonly DefaultAuthorizationPolicyProvider _fallback = new(options);

    public Task<AuthorizationPolicy> GetDefaultPolicyAsync() => _fallback.GetDefaultPolicyAsync();
    public Task<AuthorizationPolicy?> GetFallbackPolicyAsync() => _fallback.GetFallbackPolicyAsync();

    public Task<AuthorizationPolicy?> GetPolicyAsync(string policyName)
    {
        if (!policyName.StartsWith(RequireScreenAttribute.PolicyPrefix, StringComparison.Ordinal))
            return _fallback.GetPolicyAsync(policyName);

        var body = policyName[RequireScreenAttribute.PolicyPrefix.Length..];
        var sep = body.IndexOf(':');
        if (sep < 0 || !int.TryParse(body[..sep], out var access)) return Task.FromResult<AuthorizationPolicy?>(null);

        var urls = body[(sep + 1)..].Split('|', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        var policy = new AuthorizationPolicyBuilder()
            .RequireAuthenticatedUser()
            .AddRequirements(new ScreenRequirement((ScreenAccess)access, urls))
            .Build();
        return Task.FromResult<AuthorizationPolicy?>(policy);
    }
}
