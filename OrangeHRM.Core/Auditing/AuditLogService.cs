using Microsoft.EntityFrameworkCore;
using OrangeHRM.Core.Auditing;
using OrangeHRM.Data;
using OrangeHRM.Entities;

namespace OrangeHRM.Core.Services;

public class AuditSearch
{
    public string? Table { get; set; }
    public string? Key { get; set; }
    public string? User { get; set; }
    public string? Action { get; set; }
    public DateTime? From { get; set; }
    public DateTime? To { get; set; }
}

public interface IAuditLogService
{
    /// <summary>false bila tabel app_audit_log belum dibuat (jalankan database/05_create_audit_log.sql).</summary>
    Task<bool> IsAvailableAsync(CancellationToken ct = default);
    Task<(List<AuditLog> Items, int Total)> SearchAsync(AuditSearch search, int page, int pageSize, CancellationToken ct = default);
    Task<List<string>> GetTablesAsync(CancellationToken ct = default);
}

public class AuditLogService(OrangeHRMContext db, AuditState state) : IAuditLogService
{
    public Task<bool> IsAvailableAsync(CancellationToken ct = default) => state.IsAvailableAsync(db, ct);

    public async Task<(List<AuditLog> Items, int Total)> SearchAsync(AuditSearch s, int page, int pageSize, CancellationToken ct = default)
    {
        if (!await IsAvailableAsync(ct)) return (new(), 0);
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 200);
        var q = db.AuditLogs.AsNoTracking().AsQueryable();
        if (!string.IsNullOrWhiteSpace(s.Table)) q = q.Where(a => a.TableName == s.Table);
        if (!string.IsNullOrWhiteSpace(s.Key)) q = q.Where(a => a.EntityKey == s.Key.Trim());
        if (!string.IsNullOrWhiteSpace(s.User)) q = q.Where(a => a.UserName != null && a.UserName.Contains(s.User.Trim()));
        if (!string.IsNullOrWhiteSpace(s.Action)) q = q.Where(a => a.Action == s.Action);
        if (s.From is DateTime from) q = q.Where(a => a.OccurredAt >= from.Date);
        if (s.To is DateTime to) { var end = to.Date.AddDays(1); q = q.Where(a => a.OccurredAt < end); }
        var total = await q.CountAsync(ct);
        var items = await q.OrderByDescending(a => a.Id).Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(ct);
        return (items, total);
    }

    public async Task<List<string>> GetTablesAsync(CancellationToken ct = default) =>
        await IsAvailableAsync(ct)
            ? await db.AuditLogs.AsNoTracking().Where(a => a.TableName != null).Select(a => a.TableName!).Distinct().OrderBy(t => t).ToListAsync(ct)
            : new List<string>();
}
