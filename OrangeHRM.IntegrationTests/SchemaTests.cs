using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using OrangeHRM.Entities;

namespace OrangeHRM.IntegrationTests;

/// <summary>Model EF Core harus cocok dengan skema db_orangehrm (tabel, kolom, panjang string, nullability).</summary>
public class SchemaTests
{
    private sealed class DbColumn
    {
        public string Table { get; set; } = "";
        public string Column { get; set; } = "";
        public string Type { get; set; } = "";
        public bool Nullable { get; set; }
        public int? MaxLength { get; set; }
    }

    private static async Task<List<DbColumn>> LoadColumnsAsync(OrangeHRM.Data.OrangeHRMContext db) =>
        await db.Database.SqlQueryRaw<DbColumn>(
            """
            SELECT TABLE_NAME AS [Table], COLUMN_NAME AS [Column], DATA_TYPE AS [Type],
                   CAST(CASE WHEN IS_NULLABLE = 'YES' THEN 1 ELSE 0 END AS bit) AS [Nullable],
                   CHARACTER_MAXIMUM_LENGTH AS [MaxLength]
            FROM INFORMATION_SCHEMA.COLUMNS WHERE TABLE_SCHEMA = 'orangehrm_db'
            """).ToListAsync();

    [SqlServerFact]
    public async Task EveryMappedColumn_ExistsInDatabase_WithCompatibleLength()
    {
        await using var db = SqlServer.CreateContext();
        var columns = (await LoadColumnsAsync(db)).ToDictionary(c => (c.Table.ToLowerInvariant(), c.Column.ToLowerInvariant()));
        var tables = columns.Keys.Select(k => k.Item1).ToHashSet();
        var problems = new List<string>();

        foreach (var entity in db.Model.GetEntityTypes().Where(e => !e.IsOwned()))
        {
            var table = entity.GetTableName();
            if (table is null) continue;
            if (!tables.Contains(table.ToLowerInvariant()))
            {
                // tabel tambahan SiPalingHRM yang dibuat lewat script terpisah boleh belum ada
                if (entity.ClrType != typeof(AuditLog)) problems.Add($"Tabel tidak ada: {table} ({entity.ClrType.Name})");
                continue;
            }
            var store = StoreObjectIdentifier.Table(table, entity.GetSchema());
            foreach (var p in entity.GetProperties())
            {
                var name = p.GetColumnName(store);
                if (name is null) continue;
                if (!columns.TryGetValue((table.ToLowerInvariant(), name.ToLowerInvariant()), out var col))
                {
                    problems.Add($"Kolom tidak ada: {table}.{name} ({entity.ClrType.Name}.{p.Name})");
                    continue;
                }
                // panjang string di model tidak boleh melebihi kolom DB (-1 = max)
                if (p.GetMaxLength() is int len && col.MaxLength is int dbLen && dbLen > 0 && len > dbLen)
                    problems.Add($"Panjang {table}.{name}: model {len} > db {dbLen}");
                // properti non-nullable di model untuk kolom nullable di DB → error saat membaca NULL
                var clr = p.ClrType;
                var clrNullable = !clr.IsValueType || System.Nullable.GetUnderlyingType(clr) is not null;
                if (col.Nullable && !clrNullable && !p.IsKey())
                    problems.Add($"Nullability {table}.{name}: kolom NULL tapi properti {entity.ClrType.Name}.{p.Name} ({clr.Name}) non-nullable");
            }
        }
        Assert.True(problems.Count == 0, string.Join(Environment.NewLine, problems));
    }

    /// <summary>Membaca 1 baris dari setiap tabel menangkap salah tipe (mis. int vs bigint, bit vs smallint).</summary>
    [SqlServerFact]
    public async Task EveryEntity_CanBeQueried()
    {
        await using var db = SqlServer.CreateContext();
        var tables = (await LoadColumnsAsync(db)).Select(c => c.Table.ToLowerInvariant()).ToHashSet();
        var failures = new List<string>();
        var method = typeof(SchemaTests).GetMethod(nameof(QueryOneAsync), System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static)!;
        foreach (var entity in db.Model.GetEntityTypes().Where(e => !e.IsOwned() && e.GetTableName() is { } t && tables.Contains(t.ToLowerInvariant())))
        {
            try
            {
                await (Task)method.MakeGenericMethod(entity.ClrType).Invoke(null, new object[] { db })!;
            }
            catch (Exception ex)
            {
                failures.Add($"{entity.ClrType.Name}: {ex.GetBaseException().Message}");
            }
        }
        Assert.True(failures.Count == 0, string.Join(Environment.NewLine, failures));
    }

    private static Task<List<T>> QueryOneAsync<T>(OrangeHRM.Data.OrangeHRMContext db) where T : class =>
        db.Set<T>().AsNoTracking().Take(1).ToListAsync();
}
