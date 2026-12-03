using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc.Authorization;
using OrangeHRM.Core;
using OrangeHRM.Web.Infrastructure;

var builder = WebApplication.CreateBuilder(args);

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
        o.Cookie.SecurePolicy = CookieSecurePolicy.SameAsRequest;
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

var app = builder.Build();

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

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}");

app.Run();
