using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace OrangeHRM.Data;

public static class ServiceCollectionExtensions
{
    /// <summary>Daftarkan <see cref="OrangeHRMContext"/> (SQL Server) ke DI.</summary>
    /// <param name="configure">Opsi tambahan, mis. interceptor audit.</param>
    public static IServiceCollection AddOrangeHrmData(this IServiceCollection services, string connectionString,
        Action<IServiceProvider, DbContextOptionsBuilder>? configure = null)
    {
        if (string.IsNullOrWhiteSpace(connectionString))
            throw new InvalidOperationException(
                "Connection string 'OrangeHRM' belum diisi. Atur di appsettings.json atau user-secrets.");

        services.AddDbContext<OrangeHRMContext>((sp, opt) =>
        {
            opt.UseSqlServer(connectionString, sql => sql.EnableRetryOnFailure(3));
            configure?.Invoke(sp, opt);
        });
        return services;
    }
}
