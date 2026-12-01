using Microsoft.AspNetCore.OpenApi;
using Microsoft.OpenApi;

namespace OrangeHRM.Api.Infrastructure;

/// <summary>Judul &amp; deskripsi dokumen OpenAPI.</summary>
internal sealed class OpenApiDocumentInfoTransformer : IOpenApiDocumentTransformer
{
    public Task TransformAsync(OpenApiDocument document, OpenApiDocumentTransformerContext context, CancellationToken cancellationToken)
    {
        document.Info.Title = "SiPalingHRM API";
        document.Info.Version = "v1";
        document.Info.Description =
            "REST API SiPalingHRM (re-engineering OrangeHRM). " +
            "Login lewat **POST /api/auth/login** dengan user OrangeHRM, lalu pakai `accessToken` sebagai Bearer token.";
        return Task.CompletedTask;
    }
}

/// <summary>
/// Menambahkan security scheme JWT Bearer ke dokumen OpenAPI agar Scalar menampilkan
/// input token dan mengirim header Authorization di setiap request.
/// </summary>
internal sealed class BearerSecuritySchemeTransformer : IOpenApiDocumentTransformer
{
    public const string SchemeName = "Bearer";

    public Task TransformAsync(OpenApiDocument document, OpenApiDocumentTransformerContext context, CancellationToken cancellationToken)
    {
        document.Components ??= new OpenApiComponents();
        document.Components.SecuritySchemes ??= new Dictionary<string, IOpenApiSecurityScheme>();
        document.Components.SecuritySchemes[SchemeName] = new OpenApiSecurityScheme
        {
            Type = SecuritySchemeType.Http,
            Scheme = "bearer",
            BearerFormat = "JWT",
            In = ParameterLocation.Header,
            Description = "JWT dari POST /api/auth/login (field accessToken).",
        };

        document.Security ??= new List<OpenApiSecurityRequirement>();
        document.Security.Add(new OpenApiSecurityRequirement
        {
            [new OpenApiSecuritySchemeReference(SchemeName, document)] = new List<string>(),
        });
        return Task.CompletedTask;
    }
}
