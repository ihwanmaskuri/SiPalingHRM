using Microsoft.EntityFrameworkCore;
using OrangeHRM.Data;

namespace OrangeHRM.IntegrationTests;

/// <summary>
/// Test ini berjalan terhadap SQL Server sungguhan (db_orangehrm, schema orangehrm_db).
/// Atur environment variable ORANGEHRM_TEST_DB = connection string; tanpa itu test di-skip.
/// Semua penulisan dilakukan di dalam transaksi yang di-rollback, sehingga data tidak berubah.
/// </summary>
public static class SqlServer
{
    public const string EnvVar = "ORANGEHRM_TEST_DB";
    public static string? ConnectionString => Environment.GetEnvironmentVariable(EnvVar);

    /// <summary>DbContext tanpa retry strategy agar transaksi manual (rollback) bisa dipakai.</summary>
    public static OrangeHRMContext CreateContext() =>
        new(new DbContextOptionsBuilder<OrangeHRMContext>().UseSqlServer(ConnectionString!).Options);
}

/// <summary>[Fact] yang otomatis di-skip bila ORANGEHRM_TEST_DB tidak diisi.</summary>
public sealed class SqlServerFactAttribute : FactAttribute
{
    public SqlServerFactAttribute()
    {
        if (string.IsNullOrWhiteSpace(SqlServer.ConnectionString))
            Skip = $"Set environment variable {SqlServer.EnvVar} untuk menjalankan test integrasi SQL Server.";
    }
}
