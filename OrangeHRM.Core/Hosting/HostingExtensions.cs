using System.Net;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Hosting;
using OrangeHRM.Data;

namespace OrangeHRM.Core.Hosting;

/// <summary>
/// Pengaturan hosting bersama Web &amp; API untuk production: validasi konfigurasi, reverse proxy (forwarded headers),
/// penyimpanan kunci Data Protection, health check, rate limit login, dan security header.
/// </summary>
public static class HostingExtensions
{
    public const string LoginRateLimitPolicy = "login";
    public const string ApplicationName = "SiPalingHRM";

    public static IServiceCollection AddOrangeHrmHosting(this IServiceCollection services, IConfiguration config, IHostEnvironment env)
    {
        ValidateConfiguration(config, env);

        // Di belakang IIS/ARR/nginx: percayai header X-Forwarded-* hanya dari proxy yang dikonfigurasi
        services.Configure<ForwardedHeadersOptions>(o =>
        {
            o.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto | ForwardedHeaders.XForwardedHost;
            foreach (var ip in config.GetSection("Hosting:KnownProxies").Get<string[]>() ?? Array.Empty<string>())
                if (IPAddress.TryParse(ip, out var addr)) o.KnownProxies.Add(addr);
        });

        // Kunci enkripsi cookie/antiforgery disimpan permanen agar login tidak hilang saat restart / app pool recycle,
        // dan sama antar instance (load balancer) bila folder dibagi.
        var dp = services.AddDataProtection().SetApplicationName(ApplicationName);
        if (config["DataProtection:KeysPath"] is { Length: > 0 } keysPath)
            dp.PersistKeysToFileSystem(new DirectoryInfo(keysPath));

        services.AddHealthChecks().AddCheck<DatabaseHealthCheck>("database", tags: new[] { "ready" });

        // Batasi percobaan login per IP (brute force)
        var permit = config.GetValue("Hosting:LoginAttemptsPerMinute", 10);
        services.AddRateLimiter(o =>
        {
            o.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            o.AddPolicy(LoginRateLimitPolicy, ctx => RateLimitPartition.GetFixedWindowLimiter(
                ctx.Connection.RemoteIpAddress?.ToString() ?? "unknown",
                _ => new FixedWindowRateLimiterOptions { PermitLimit = permit, Window = TimeSpan.FromMinutes(1), QueueLimit = 0 }));
        });
        return services;
    }

    /// <summary>Gagal cepat saat startup bila konfigurasi production tidak aman/lengkap.</summary>
    public static void ValidateConfiguration(IConfiguration config, IHostEnvironment env)
    {
        var cs = config.GetConnectionString("OrangeHRM");
        if (string.IsNullOrWhiteSpace(cs))
            throw new InvalidOperationException("ConnectionStrings:OrangeHRM belum diisi (environment variable ConnectionStrings__OrangeHRM).");
        if (env.IsProduction())
        {
            if (cs.Contains("TrustServerCertificate=True", StringComparison.OrdinalIgnoreCase) && !config.GetValue("Hosting:AllowTrustServerCertificate", false))
                throw new InvalidOperationException(
                    "Production: connection string memakai TrustServerCertificate=True. Pasang sertifikat SQL Server yang valid, " +
                    "atau set Hosting:AllowTrustServerCertificate=true bila memang disengaja (mis. SQL Server di mesin yang sama).");
            if (string.IsNullOrWhiteSpace(config["DataProtection:KeysPath"]))
                throw new InvalidOperationException("Production: DataProtection:KeysPath wajib diisi (folder kunci enkripsi cookie yang permanen).");
        }
    }

    /// <summary>Middleware awal pipeline: forwarded headers, security header, rate limiter.</summary>
    public static WebApplication UseOrangeHrmHosting(this WebApplication app, string? contentSecurityPolicy = null)
    {
        app.UseForwardedHeaders();
        app.Use(async (ctx, next) =>
        {
            var h = ctx.Response.Headers;
            h["X-Content-Type-Options"] = "nosniff";
            h["X-Frame-Options"] = "SAMEORIGIN";
            h["Referrer-Policy"] = "strict-origin-when-cross-origin";
            h["Permissions-Policy"] = "camera=(), microphone=(), geolocation=()";
            if (contentSecurityPolicy is not null) h["Content-Security-Policy"] = contentSecurityPolicy;
            await next();
        });
        app.UseRateLimiter();
        return app;
    }

    /// <summary>/health (liveness, tanpa DB) dan /health/ready (cek koneksi database). Anonim, tanpa detail sensitif.</summary>
    public static WebApplication MapOrangeHrmHealth(this WebApplication app)
    {
        app.MapHealthChecks("/health", new Microsoft.AspNetCore.Diagnostics.HealthChecks.HealthCheckOptions { Predicate = _ => false }).AllowAnonymous();
        app.MapHealthChecks("/health/ready", new Microsoft.AspNetCore.Diagnostics.HealthChecks.HealthCheckOptions { Predicate = c => c.Tags.Contains("ready") }).AllowAnonymous();
        return app;
    }
}

public sealed class DatabaseHealthCheck(OrangeHRMContext db) : IHealthCheck
{
    public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken ct = default)
    {
        try
        {
            return await db.Database.CanConnectAsync(ct) ? HealthCheckResult.Healthy() : HealthCheckResult.Unhealthy("Tidak bisa terhubung ke database.");
        }
        catch (Exception ex)
        {
            return HealthCheckResult.Unhealthy("Tidak bisa terhubung ke database.", ex);
        }
    }
}
