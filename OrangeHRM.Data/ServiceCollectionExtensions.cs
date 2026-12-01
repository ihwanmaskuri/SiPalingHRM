using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace OrangeHRM.Data;

public static class ServiceCollectionExtensions
{
    /// <summary>Daftarkan <see cref="OrangeHRMContext"/> (SQL Server) ke DI.</summary>
    public static IServiceCollection AddOrangeHrmData(this IServiceCollection services, string connectionString)
    {
        if (string.IsNullOrWhiteSpace(connectionString))
            throw new InvalidOperationException(
                "Connection string 'OrangeHRM' belum diisi. Atur di appsettings.json atau user-secrets.");

        services.AddDbContext<OrangeHRMContext>(opt =>
            opt.UseSqlServer(connectionString, sql => sql.EnableRetryOnFailure(3)));
        return services;
    }
}
