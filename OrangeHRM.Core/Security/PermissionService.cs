using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using OrangeHRM.Data;

namespace OrangeHRM.Core.Security;

public interface IPermissionService
{
    /// <summary>
    /// Role efektif seperti OrangeHRM: role yang di-assign (Admin/ESS) + ESS bila user terhubung ke employee
    /// + role dinamis (Supervisor, HiringManager, Interviewer, ProjectAdmin, Reviewer) dari data.
    /// </summary>
    Task<IReadOnlyList<string>> GetEffectiveRolesAsync(string assignedRole, int? empNumber, CancellationToken ct = default);

    /// <summary>Hak akses per screen (kunci = ohrm_screen.action_url), digabung dari semua role.</summary>
    Task<IReadOnlyDictionary<string, CrudPermission>> GetScreenPermissionsAsync(IEnumerable<string> roles, CancellationToken ct = default);

    Task<bool> CanAccessScreenAsync(IEnumerable<string> roles, string actionUrl, ScreenAccess access = ScreenAccess.Read, CancellationToken ct = default);

    /// <summary>Hak akses data group. self = true untuk data milik user sendiri.</summary>
    Task<CrudPermission> GetDataGroupPermissionAsync(IEnumerable<string> roles, string dataGroup, bool self, CancellationToken ct = default);

    /// <summary>Semua bawahan (langsung + tidak langsung, rekursif) dari seorang atasan.</summary>
    Task<IReadOnlyList<int>> GetSubordinatesAsync(int supervisorEmpNumber, CancellationToken ct = default);

    Task<bool> IsSupervisorOfAsync(int supervisorEmpNumber, int subordinateEmpNumber, CancellationToken ct = default);

    /// <summary>Hapus cache hak akses (panggil setelah konfigurasi role diubah).</summary>
    void InvalidateCache();
}

public class PermissionService(OrangeHRMContext db, IMemoryCache cache) : IPermissionService
{
    private static readonly TimeSpan CacheDuration = TimeSpan.FromMinutes(10);
    private static CancellationTokenSource _cacheVersion = new();

    public async Task<IReadOnlyList<string>> GetEffectiveRolesAsync(string assignedRole, int? empNumber, CancellationToken ct = default)
    {
        var roles = new List<string> { assignedRole };
        if (empNumber is not int emp) return roles;

        if (!roles.Contains(Roles.Ess)) roles.Add(Roles.Ess);

        if (await db.EmpReportTos.AnyAsync(r => r.SupervisorEmpNumber == emp, ct)) roles.Add(Roles.Supervisor);
        if (await db.JobVacancies.AnyAsync(v => v.HiringManagerId == emp, ct)) roles.Add(Roles.HiringManager);
        if (await db.JobInterviewInterviewers.AnyAsync(i => i.InterviewerEmpNumber == emp, ct)) roles.Add(Roles.Interviewer);
        if (await db.ProjectAdmins.AnyAsync(p => p.EmpNumber == emp, ct)) roles.Add(Roles.ProjectAdmin);
        if (await db.PerformanceTrackerReviewers.AnyAsync(p => p.ReviewerEmpNumber == emp
                && db.PerformanceTrackers.Any(t => t.Id == p.PerformanceTrackId && t.Status != Entities.PerformanceTracker.StatusDeleted), ct))
            roles.Add(Roles.Reviewer);

        return roles;
    }

    public async Task<IReadOnlyDictionary<string, CrudPermission>> GetScreenPermissionsAsync(IEnumerable<string> roles, CancellationToken ct = default)
    {
        var roleList = Normalize(roles);
        var key = "perm:screen:" + string.Join('|', roleList);
        if (cache.TryGetValue(key, out IReadOnlyDictionary<string, CrudPermission>? cached) && cached is not null)
            return cached;

        var rows = await db.UserRoleScreens.AsNoTracking()
            .Where(x => roleList.Contains(x.UserRole!.Name))
            .Select(x => new { x.Screen!.ActionUrl, x.CanRead, x.CanCreate, x.CanUpdate, x.CanDelete })
            .ToListAsync(ct);

        var result = new Dictionary<string, CrudPermission>(StringComparer.OrdinalIgnoreCase);
        foreach (var r in rows)
        {
            var p = new CrudPermission(r.CanRead, r.CanCreate, r.CanUpdate, r.CanDelete);
            result[r.ActionUrl] = result.TryGetValue(r.ActionUrl, out var existing) ? existing.Or(p) : p;
        }

        Set(key, result);
        return result;
    }

    public async Task<bool> CanAccessScreenAsync(IEnumerable<string> roles, string actionUrl, ScreenAccess access = ScreenAccess.Read, CancellationToken ct = default)
    {
        var perms = await GetScreenPermissionsAsync(roles, ct);
        return perms.TryGetValue(actionUrl, out var p) && p.Allows(access);
    }

    public async Task<CrudPermission> GetDataGroupPermissionAsync(IEnumerable<string> roles, string dataGroup, bool self, CancellationToken ct = default)
    {
        var roleList = Normalize(roles);
        var key = "perm:dg:" + string.Join('|', roleList);
        if (!cache.TryGetValue(key, out Dictionary<(string, bool), CrudPermission>? map) || map is null)
        {
            var rows = await db.UserRoleDataGroups.AsNoTracking()
                .Where(x => roleList.Contains(x.UserRole!.Name))
                .Select(x => new { x.DataGroup!.Name, x.Self, x.CanRead, x.CanCreate, x.CanUpdate, x.CanDelete })
                .ToListAsync(ct);

            map = new Dictionary<(string, bool), CrudPermission>();
            foreach (var r in rows)
            {
                var k = (r.Name.ToLowerInvariant(), r.Self == 1);
                var p = new CrudPermission(r.CanRead == 1, r.CanCreate == 1, r.CanUpdate == 1, r.CanDelete == 1);
                map[k] = map.TryGetValue(k, out var e) ? e.Or(p) : p;
            }
            Set(key, map);
        }

        var name = dataGroup.ToLowerInvariant();
        var result = map.GetValueOrDefault((name, false));
        // Untuk data milik sendiri berlaku gabungan baris self=0 dan self=1 (perilaku OrangeHRM).
        if (self) result = result.Or(map.GetValueOrDefault((name, true)));
        return result;
    }

    public async Task<IReadOnlyList<int>> GetSubordinatesAsync(int supervisorEmpNumber, CancellationToken ct = default)
    {
        var all = await db.EmpReportTos.AsNoTracking()
            .Select(r => new { r.SupervisorEmpNumber, r.SubordinateEmpNumber })
            .ToListAsync(ct);
        var bySup = all.ToLookup(r => r.SupervisorEmpNumber, r => r.SubordinateEmpNumber);

        var result = new HashSet<int>();
        var queue = new Queue<int>();
        queue.Enqueue(supervisorEmpNumber);
        while (queue.Count > 0)
        {
            foreach (var sub in bySup[queue.Dequeue()])
                if (sub != supervisorEmpNumber && result.Add(sub)) queue.Enqueue(sub);
        }
        return result.ToList();
    }

    public async Task<bool> IsSupervisorOfAsync(int supervisorEmpNumber, int subordinateEmpNumber, CancellationToken ct = default) =>
        (await GetSubordinatesAsync(supervisorEmpNumber, ct)).Contains(subordinateEmpNumber);

    public void InvalidateCache()
    {
        // Tidak di-Dispose: thread lain mungkin masih membaca Token dari instance lama.
        var old = Interlocked.Exchange(ref _cacheVersion, new CancellationTokenSource());
        old.Cancel();
    }

    private void Set(string key, object value) =>
        cache.Set(key, value, new MemoryCacheEntryOptions()
            .SetAbsoluteExpiration(CacheDuration)
            .AddExpirationToken(new Microsoft.Extensions.Primitives.CancellationChangeToken(_cacheVersion.Token)));

    private static List<string> Normalize(IEnumerable<string> roles) =>
        roles.Where(r => !string.IsNullOrWhiteSpace(r)).Distinct(StringComparer.OrdinalIgnoreCase)
             .OrderBy(r => r, StringComparer.OrdinalIgnoreCase).ToList();
}
