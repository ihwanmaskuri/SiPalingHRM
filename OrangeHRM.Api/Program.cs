using System.Text;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc.Authorization;
using Microsoft.IdentityModel.Tokens;
using OrangeHRM.Api.Infrastructure;
using OrangeHRM.Core;
using OrangeHRM.Core.Hosting;
using Scalar.AspNetCore;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddOrangeHrmHosting(builder.Configuration, builder.Environment);
builder.Services.AddOrangeHrmCore(builder.Configuration.GetConnectionString("OrangeHRM") ?? string.Empty);

var jwt = builder.Configuration.GetSection("Jwt").Get<JwtOptions>() ?? new JwtOptions();
if (string.IsNullOrWhiteSpace(jwt.Key) || Encoding.UTF8.GetByteCount(jwt.Key) < 32)
    throw new InvalidOperationException("Jwt:Key wajib diisi minimal 32 karakter (gunakan user-secrets / environment variable).");
if (!builder.Environment.IsDevelopment() && jwt.Key.Contains("DEV-ONLY", StringComparison.OrdinalIgnoreCase))
    throw new InvalidOperationException("Jwt:Key masih memakai key contoh Development. Buat key acak baru untuk environment ini.");
builder.Services.AddSingleton(jwt);
builder.Services.AddSingleton<JwtTokenService>();

builder.Services
    .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(o =>
    {
        o.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidIssuer = jwt.Issuer,
            ValidateAudience = true,
            ValidAudience = jwt.Audience,
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwt.Key)),
            ValidateLifetime = true,
            ClockSkew = TimeSpan.FromMinutes(1),
        };
    });
builder.Services.AddAuthorization();

builder.Services
    .AddControllers(o =>
    {
        o.Filters.Add(new AuthorizeFilter(new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build()));
        o.Filters.Add<BusinessRuleExceptionFilter>();
        o.SuppressImplicitRequiredAttributeForNonNullableReferenceTypes = true;
    })
    .AddJsonOptions(o =>
    {
        o.JsonSerializerOptions.ReferenceHandler = ReferenceHandler.IgnoreCycles;
        o.JsonSerializerOptions.DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull;
    });

builder.Services.AddOpenApi(o =>
{
    o.AddDocumentTransformer<OpenApiDocumentInfoTransformer>();
    o.AddDocumentTransformer<BearerSecuritySchemeTransformer>();
});
builder.Services.AddProblemDetails();

var app = builder.Build();

app.UseOrangeHrmHosting();
app.UseExceptionHandler();
if (!app.Environment.IsDevelopment()) app.UseHsts();
if (app.Environment.IsDevelopment())
{
    // Dokumen OpenAPI: /openapi/v1.json  |  UI dokumentasi Scalar: /scalar
    app.MapOpenApi().AllowAnonymous();
    app.MapScalarApiReference(options => options
            .WithTitle("SiPalingHRM API")
            .AddPreferredSecuritySchemes(BearerSecuritySchemeTransformer.SchemeName)
            .DisableAgent())
        .AllowAnonymous();
}

app.UseHttpsRedirection();
app.UseAuthentication();
app.UseAuthorization();
app.MapOrangeHrmHealth();
app.MapControllers();

app.Run();
