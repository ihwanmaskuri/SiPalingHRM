using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc.Authorization;
using OrangeHRM.Core;
using OrangeHRM.Core.Hosting;
using OrangeHRM.Web.Infrastructure;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddOrangeHrmHosting(builder.Configuration, builder.Environment);
builder.Services.AddOrangeHrmCore(builder.Configuration.GetConnectionString("OrangeHRM") ?? string.Empty);
builder.Services.AddOrangeHrmMailQueueWorker();
builder.Services.AddScoped<ViewTranslator>();

builder.Services
    .AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(o =>
    {
        o.LoginPath = "/Account/Login";
        o.LogoutPath = "/Account/Logout";
        o.AccessDeniedPath = "/Account/AccessDenied";
        o.Cookie.Name = "SiPalingHRM.Auth";
        o.Cookie.HttpOnly = true;
        // Production: cookie hanya lewat HTTPS
        o.Cookie.SecurePolicy = builder.Environment.IsDevelopment() ? CookieSecurePolicy.SameAsRequest : CookieSecurePolicy.Always;
        o.Cookie.SameSite = SameSiteMode.Lax;
        o.ExpireTimeSpan = TimeSpan.FromHours(8);
        o.SlidingExpiration = true;
        // Cek ulang status user & role dinamis (Supervisor, dll.) setiap 5 menit
        o.Events.OnValidatePrincipal = SessionRevalidation.ValidateAsync;
    });

builder.Services.AddControllersWithViews(o =>
{
    // Semua halaman wajib login, kecuali yang diberi [AllowAnonymous]
    o.Filters.Add(new AuthorizeFilter(new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build()));
    o.Filters.Add<BusinessRuleExceptionFilter>();
    // Entity dipakai langsung sebagai model form; validasi hanya dari atribut [Required] eksplisit.
    o.SuppressImplicitRequiredAttributeForNonNullableReferenceTypes = true;
});

builder.Services.AddAntiforgery(o =>
{
    o.Cookie.Name = "SiPalingHRM.Antiforgery";
    o.Cookie.SecurePolicy = builder.Environment.IsDevelopment() ? CookieSecurePolicy.SameAsRequest : CookieSecurePolicy.Always;
});

var app = builder.Build();

// CSP: Bootstrap & ikon dari cdn.jsdelivr.net; beberapa view memakai script/style inline.
app.UseOrangeHrmHosting(
    "default-src 'self'; script-src 'self' 'unsafe-inline' https://cdn.jsdelivr.net; style-src 'self' 'unsafe-inline' https://cdn.jsdelivr.net; " +
    "font-src 'self' https://cdn.jsdelivr.net data:; img-src 'self' data: blob:; connect-src 'self'; frame-ancestors 'self'; " +
    "form-action 'self'; base-uri 'self'; object-src 'none'");

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
}

// Format angka/tanggal konsisten (desimal pakai titik) agar binding form angka tidak tergantung locale server.
app.UseRequestLocalization(new RequestLocalizationOptions()
    .SetDefaultCulture("en-US")
    .AddSupportedCultures("en-US")
    .AddSupportedUICultures("en-US"));

app.UseHttpsRedirection();
app.UseStaticFiles();
app.UseRouting();
app.UseAuthentication();
app.UseAuthorization();
app.UseMiddleware<LanguageMiddleware>();

app.MapOrangeHrmHealth();
app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}");

app.Run();
