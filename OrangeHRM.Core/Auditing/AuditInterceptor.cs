using System.Runtime.CompilerServices;
using System.Security.Claims;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using OrangeHRM.Core.Security;
using OrangeHRM.Data;
using OrangeHRM.Entities;

namespace OrangeHRM.Core.Auditing;

/// <summary>Status tabel audit (dicek sekali, dicek ulang tiap 10 menit bila belum ada).</summary>
public sealed class AuditState
{
    private bool? _available;
    private DateTime _checkedAt;
    private readonly SemaphoreSlim _lock = new(1, 1);

    public async Task<bool> IsAvailableAsync(DbContext ctx, CancellationToken ct)
    {
        if (!ctx.Database.IsRelational()) return true;   // InMemory (test)
        if (_available == true || (_available == false && DateTime.UtcNow - _checkedAt < TimeSpan.FromMinutes(10))) return _available.Value;
        await _lock.WaitAsync(ct);
        try
        {
            if (_available is null || DateTime.UtcNow - _checkedAt >= TimeSpan.FromMinutes(10))
            {
                _available = await ctx.Database.SqlQueryRaw<int>(
                    "SELECT CASE WHEN OBJECT_ID(N'[orangehrm_db].[app_audit_log]', N'U') IS NULL THEN 0 ELSE 1 END AS [Value]").SingleAsync(ct) == 1;
                _checkedAt = DateTime.UtcNow;
            }
            return _available.Value;
        }
        finally
        {
            _lock.Release();
        }
    }
}

/// <summary>
/// Mencatat setiap INSERT/UPDATE/DELETE lewat EF Core ke app_audit_log (siapa, kapan, apa yang berubah).
/// Nilai kolom sensitif (password/secret/token) dan isi file tidak disimpan. Kegagalan audit tidak membatalkan transaksi utama.
/// </summary>
public sealed class AuditInterceptor(IHttpContextAccessor http, AuditState state, IConfiguration config, ILogger<AuditInterceptor> log)
    : SaveChangesInterceptor
{
    private sealed record Pending(EntityEntry Entry, string Action, Dictionary<string, object?> Changes, string? KeyBefore);
    private sealed class Box { public List<Pending>? Items; public bool Writing; }

    private static readonly ConditionalWeakTable<DbContext, Box> Boxes = new();
    private static readonly Regex Sensitive = new("password|secret|token|salt|hash", RegexOptions.IgnoreCase | RegexOptions.Compiled);
    /// <summary>Entity yang tidak diaudit (log/antrian teknis).</summary>
    private static readonly HashSet<Type> Skip = new() { typeof(AuditLog), typeof(MailQueueItem) };

    private bool Enabled => config.GetValue("Audit:Enabled", true);

    public override async ValueTask<InterceptionResult<int>> SavingChangesAsync(DbContextEventData eventData, InterceptionResult<int> result, CancellationToken ct = default)
    {
        await CaptureAsync(eventData.Context, ct);
        return result;
    }

    public override InterceptionResult<int> SavingChanges(DbContextEventData eventData, InterceptionResult<int> result)
    {
        CaptureAsync(eventData.Context, default).GetAwaiter().GetResult();
        return result;
    }

    public override async ValueTask<int> SavedChangesAsync(SaveChangesCompletedEventData eventData, int result, CancellationToken ct = default)
    {
        await WriteAsync(eventData.Context, ct);
        return result;
    }

    public override int SavedChanges(SaveChangesCompletedEventData eventData, int result)
    {
        WriteAsync(eventData.Context, default).GetAwaiter().GetResult();
        return result;
    }

    public override void SaveChangesFailed(DbContextErrorEventData eventData)
    {
        if (eventData.Context is { } ctx && Boxes.TryGetValue(ctx, out var box) && !box.Writing) box.Items = null;
    }

    public override Task SaveChangesFailedAsync(DbContextErrorEventData eventData, CancellationToken ct = default)
    {
        SaveChangesFailed(eventData);
        return Task.CompletedTask;
    }

    private async Task CaptureAsync(DbContext? ctx, CancellationToken ct)
    {
        if (ctx is null || !Enabled) return;
        var box = Boxes.GetOrCreateValue(ctx);
        if (box.Writing) return;
        box.Items = null;
        try
        {
            if (!await state.IsAvailableAsync(ctx, ct)) return;
            var items = new List<Pending>();
            foreach (var e in ctx.ChangeTracker.Entries())
            {
                if (Skip.Contains(e.Entity.GetType()) || e.Metadata.IsOwned()) continue;
                switch (e.State)
                {
                    case EntityState.Added:
                        items.Add(new Pending(e, AuditLog.ActionInsert,
                            e.Properties.Where(p => p.CurrentValue is not null).ToDictionary(p => p.Metadata.Name, p => (object?)new { @new = Value(p, p.CurrentValue) }), null));
                        break;
                    case EntityState.Modified:
                        var changed = e.Properties.Where(p => p.IsModified && !Equals(p.OriginalValue, p.CurrentValue))
                            .ToDictionary(p => p.Metadata.Name, p => (object?)new { old = Value(p, p.OriginalValue), @new = Value(p, p.CurrentValue) });
                        if (changed.Count > 0) items.Add(new Pending(e, AuditLog.ActionUpdate, changed, Key(e)));
                        break;
                    case EntityState.Deleted:
                        items.Add(new Pending(e, AuditLog.ActionDelete,
                            e.Properties.Where(p => p.OriginalValue is not null).ToDictionary(p => p.Metadata.Name, p => (object?)new { old = Value(p, p.OriginalValue) }), Key(e)));
                        break;
                }
            }
            box.Items = items;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            log.LogWarning(ex, "Audit: gagal membaca perubahan");
        }
    }

    private async Task WriteAsync(DbContext? ctx, CancellationToken ct)
    {
        if (ctx is not OrangeHRMContext db || !Boxes.TryGetValue(ctx, out var box) || box.Writing || box.Items is not { Count: > 0 } items) return;
        box.Items = null;
        var user = http.HttpContext?.User;
        var userId = int.TryParse(user?.FindFirstValue(ClaimTypes.NameIdentifier), out var u) ? u : (int?)null;
        var emp = int.TryParse(user?.FindFirstValue(UserAccess.EmpNumberClaim), out var en) ? en : (int?)null;
        var now = DateTime.Now;
        var logs = items.Select(p => new AuditLog
        {
            OccurredAt = now, UserId = userId, UserName = Trunc(user?.Identity?.Name, 100), EmpNumber = emp,
            Action = p.Action, EntityName = p.Entry.Metadata.ClrType.Name, TableName = TableOf(p.Entry),
            EntityKey = Trunc(p.KeyBefore ?? Key(p.Entry), 200), Changes = JsonSerializer.Serialize(p.Changes),
            IpAddress = Trunc(http.HttpContext?.Connection.RemoteIpAddress?.ToString(), 45),
            RequestPath = Trunc(http.HttpContext is { } h ? $"{h.Request.Method} {h.Request.Path}" : null, 400),
        }).ToList();

        box.Writing = true;
        try
        {
            db.AuditLogs.AddRange(logs);
            await db.SaveChangesAsync(ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            log.LogWarning(ex, "Audit: gagal menyimpan {Count} baris audit", logs.Count);
            foreach (var l in logs) db.Entry(l).State = EntityState.Detached;   // jangan ikut tersimpan di SaveChanges berikutnya
        }
        finally
        {
            box.Writing = false;
        }
    }

    /// <summary>Nama tabel dari [Table] (berlaku juga untuk provider non-relasional seperti InMemory), fallback ke model relasional.</summary>
    private static string? TableOf(EntityEntry e) =>
        System.Reflection.CustomAttributeExtensions.GetCustomAttribute<System.ComponentModel.DataAnnotations.Schema.TableAttribute>(e.Metadata.ClrType)?.Name
        ?? e.Metadata.GetTableName();

    private static string? Key(EntityEntry e)
    {
        var pk = e.Metadata.FindPrimaryKey();
        return pk is null ? null : string.Join(",", pk.Properties.Select(p => Convert.ToString(e.Property(p.Name).CurrentValue ?? e.Property(p.Name).OriginalValue, System.Globalization.CultureInfo.InvariantCulture)));
    }

    private static object? Value(PropertyEntry p, object? value) => value switch
    {
        null => null,
        _ when Sensitive.IsMatch(p.Metadata.Name) || Sensitive.IsMatch(p.Metadata.GetColumnName() ?? "") => "***",
        byte[] b => $"[binary {b.Length} bytes]",
        string s when s.Length > 500 => s[..500] + "…",
        _ => value,
    };

    private static string? Trunc(string? s, int max) => s is null ? null : s.Length > max ? s[..max] : s;
}
