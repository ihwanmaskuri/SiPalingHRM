using Microsoft.EntityFrameworkCore;
using OrangeHRM.Data;
using OrangeHRM.Entities;

namespace OrangeHRM.Core.Services;

public record ProjectListItem(int Id, string Name, int CustomerId, string CustomerName, string? Description,
    IReadOnlyList<string> AdminNames, int ActivityCount);

/// <summary>Time → Project Info: Customers, Projects, Project Activities, Project Admins.</summary>
public interface ITimeProjectService
{
    // Customers
    Task<List<Customer>> GetCustomersAsync(CancellationToken ct = default);
    Task<Customer> SaveCustomerAsync(int id, string name, string? description, CancellationToken ct = default);
    Task DeleteCustomerAsync(int id, CancellationToken ct = default);

    // Projects
    /// <param name="onlyAdminOf">Bila diisi: hanya project yang di-admin employee ini (role ProjectAdmin).</param>
    Task<List<ProjectListItem>> GetProjectsAsync(int? customerId = null, string? name = null, int? onlyAdminOf = null, CancellationToken ct = default);
    Task<Project?> GetProjectAsync(int id, CancellationToken ct = default);
    Task<Project> SaveProjectAsync(int id, int customerId, string name, string? description, IReadOnlyCollection<int> adminEmpNumbers, CancellationToken ct = default);
    Task DeleteProjectAsync(int id, CancellationToken ct = default);
    Task<bool> IsProjectAdminAsync(int projectId, int empNumber, CancellationToken ct = default);

    // Activities
    Task<List<ProjectActivity>> GetActivitiesAsync(int projectId, CancellationToken ct = default);
    Task<ProjectActivity> SaveActivityAsync(int projectId, int activityId, string name, CancellationToken ct = default);
    Task DeleteActivityAsync(int projectId, int activityId, CancellationToken ct = default);
    /// <summary>Salin activity dari project lain (nama yang sudah ada dilewati). Mengembalikan jumlah yang disalin.</summary>
    Task<int> CopyActivitiesAsync(int fromProjectId, int toProjectId, IReadOnlyCollection<int>? activityIds = null, CancellationToken ct = default);
}

public class TimeProjectService(OrangeHRMContext db) : ITimeProjectService
{
    // ======================= Customers =======================
    public Task<List<Customer>> GetCustomersAsync(CancellationToken ct = default) =>
        db.Customers.AsNoTracking().Where(c => c.IsDeleted != true).OrderBy(c => c.Name).ToListAsync(ct);

    public async Task<Customer> SaveCustomerAsync(int id, string name, string? description, CancellationToken ct = default)
    {
        var n = Required(name, "Nama customer", 50);
        if (await db.Customers.AnyAsync(c => c.Name == n && c.IsDeleted != true && c.Id != id, ct))
            throw new BusinessRuleException($"Customer '{n}' sudah ada.");

        Customer row;
        if (id == 0) db.Customers.Add(row = new Customer { IsDeleted = false });
        else row = await db.Customers.FirstOrDefaultAsync(c => c.Id == id && c.IsDeleted != true, ct)
                   ?? throw new BusinessRuleException("Customer tidak ditemukan.");
        row.Name = n;
        row.Description = Optional(description, 255);
        await db.SaveChangesAsync(ct);
        return row;
    }

    /// <summary>Soft delete; ditolak bila customer masih punya project aktif.</summary>
    public async Task DeleteCustomerAsync(int id, CancellationToken ct = default)
    {
        var row = await db.Customers.FirstOrDefaultAsync(c => c.Id == id && c.IsDeleted != true, ct)
                  ?? throw new BusinessRuleException("Customer tidak ditemukan.");
        if (await db.Projects.AnyAsync(p => p.CustomerId == id && p.IsDeleted != true, ct))
            throw new BusinessRuleException($"Customer '{row.Name}' masih memiliki project aktif. Hapus project-nya dulu.");
        row.IsDeleted = true;
        await db.SaveChangesAsync(ct);
    }

    // ======================= Projects =======================
    public async Task<List<ProjectListItem>> GetProjectsAsync(int? customerId = null, string? name = null, int? onlyAdminOf = null, CancellationToken ct = default)
    {
        var q = db.Projects.AsNoTracking().Include(p => p.Customer).Include(p => p.Admins).ThenInclude(a => a.Employee)
            .Include(p => p.Activities).Where(p => p.IsDeleted != true);
        if (customerId.HasValue) q = q.Where(p => p.CustomerId == customerId);
        if (!string.IsNullOrWhiteSpace(name)) q = q.Where(p => p.Name!.Contains(name.Trim()));
        if (onlyAdminOf is int emp) q = q.Where(p => p.Admins.Any(a => a.EmpNumber == emp));

        var list = await q.OrderBy(p => p.Customer!.Name).ThenBy(p => p.Name).ToListAsync(ct);
        return list.Select(p => new ProjectListItem(p.Id, p.Name ?? "", p.CustomerId, p.Customer?.Name ?? "", p.Description,
            p.Admins.Select(a => a.Employee?.FullName ?? $"#{a.EmpNumber}").OrderBy(x => x).ToList(),
            p.Activities.Count(a => a.IsDeleted != true))).ToList();
    }

    public Task<Project?> GetProjectAsync(int id, CancellationToken ct = default) =>
        db.Projects.AsNoTracking().Include(p => p.Customer).Include(p => p.Admins).ThenInclude(a => a.Employee)
            .Include(p => p.Activities.Where(a => a.IsDeleted != true).OrderBy(a => a.Name))
            .FirstOrDefaultAsync(p => p.Id == id && p.IsDeleted != true, ct);

    public async Task<Project> SaveProjectAsync(int id, int customerId, string name, string? description,
        IReadOnlyCollection<int> adminEmpNumbers, CancellationToken ct = default)
    {
        var n = Required(name, "Nama project", 50);
        if (!await db.Customers.AnyAsync(c => c.Id == customerId && c.IsDeleted != true, ct)) throw new BusinessRuleException("Customer tidak valid.");
        if (await db.Projects.AnyAsync(p => p.CustomerId == customerId && p.Name == n && p.IsDeleted != true && p.Id != id, ct))
            throw new BusinessRuleException($"Project '{n}' sudah ada untuk customer ini.");
        var admins = adminEmpNumbers.Distinct().ToList();
        if (admins.Count > 0 && await db.Employees.CountAsync(e => admins.Contains(e.EmpNumber) && e.PurgedAt == null && e.TerminationId == null, ct) != admins.Count)
            throw new BusinessRuleException("Project admin harus employee aktif.");

        Project row;
        if (id == 0) db.Projects.Add(row = new Project { IsDeleted = false });
        else row = await db.Projects.Include(p => p.Admins).FirstOrDefaultAsync(p => p.Id == id && p.IsDeleted != true, ct)
                   ?? throw new BusinessRuleException("Project tidak ditemukan.");
        row.CustomerId = customerId;
        row.Name = n;
        row.Description = Optional(description, 256);

        foreach (var a in row.Admins.Where(a => !admins.Contains(a.EmpNumber)).ToList()) row.Admins.Remove(a);
        foreach (var e in admins.Where(e => row.Admins.All(a => a.EmpNumber != e))) row.Admins.Add(new ProjectAdmin { EmpNumber = e });

        await db.SaveChangesAsync(ct);
        return row;
    }

    /// <summary>Soft delete; ditolak bila project sudah dipakai di timesheet.</summary>
    public async Task DeleteProjectAsync(int id, CancellationToken ct = default)
    {
        var row = await db.Projects.FirstOrDefaultAsync(p => p.Id == id && p.IsDeleted != true, ct)
                  ?? throw new BusinessRuleException("Project tidak ditemukan.");
        if (await db.TimesheetItems.AnyAsync(t => t.ProjectId == id, ct))
            throw new BusinessRuleException($"Project '{row.Name}' sudah dipakai di timesheet, tidak bisa dihapus.");
        row.IsDeleted = true;
        await db.SaveChangesAsync(ct);
    }

    public Task<bool> IsProjectAdminAsync(int projectId, int empNumber, CancellationToken ct = default) =>
        db.ProjectAdmins.AnyAsync(a => a.ProjectId == projectId && a.EmpNumber == empNumber, ct);

    // ======================= Activities =======================
    public Task<List<ProjectActivity>> GetActivitiesAsync(int projectId, CancellationToken ct = default) =>
        db.ProjectActivities.AsNoTracking().Where(a => a.ProjectId == projectId && a.IsDeleted != true).OrderBy(a => a.Name).ToListAsync(ct);

    public async Task<ProjectActivity> SaveActivityAsync(int projectId, int activityId, string name, CancellationToken ct = default)
    {
        var n = Required(name, "Nama activity", 100);
        if (!await db.Projects.AnyAsync(p => p.Id == projectId && p.IsDeleted != true, ct)) throw new BusinessRuleException("Project tidak ditemukan.");
        if (await db.ProjectActivities.AnyAsync(a => a.ProjectId == projectId && a.Name == n && a.IsDeleted != true && a.Id != activityId, ct))
            throw new BusinessRuleException($"Activity '{n}' sudah ada di project ini.");

        ProjectActivity row;
        if (activityId == 0) db.ProjectActivities.Add(row = new ProjectActivity { ProjectId = projectId, IsDeleted = false });
        else row = await db.ProjectActivities.FirstOrDefaultAsync(a => a.Id == activityId && a.ProjectId == projectId && a.IsDeleted != true, ct)
                   ?? throw new BusinessRuleException("Activity tidak ditemukan.");
        row.Name = n;
        await db.SaveChangesAsync(ct);
        return row;
    }

    public async Task DeleteActivityAsync(int projectId, int activityId, CancellationToken ct = default)
    {
        var row = await db.ProjectActivities.FirstOrDefaultAsync(a => a.Id == activityId && a.ProjectId == projectId && a.IsDeleted != true, ct)
                  ?? throw new BusinessRuleException("Activity tidak ditemukan.");
        if (await db.TimesheetItems.AnyAsync(t => t.ActivityId == activityId, ct))
            throw new BusinessRuleException($"Activity '{row.Name}' sudah dipakai di timesheet, tidak bisa dihapus.");
        row.IsDeleted = true;
        await db.SaveChangesAsync(ct);
    }

    public async Task<int> CopyActivitiesAsync(int fromProjectId, int toProjectId, IReadOnlyCollection<int>? activityIds = null, CancellationToken ct = default)
    {
        if (fromProjectId == toProjectId) throw new BusinessRuleException("Project sumber dan tujuan sama.");
        if (!await db.Projects.AnyAsync(p => p.Id == toProjectId && p.IsDeleted != true, ct)) throw new BusinessRuleException("Project tujuan tidak ditemukan.");

        var source = await GetActivitiesAsync(fromProjectId, ct);
        if (activityIds is { Count: > 0 }) source = source.Where(a => activityIds.Contains(a.Id)).ToList();
        var existing = (await GetActivitiesAsync(toProjectId, ct)).Select(a => a.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);

        var copied = 0;
        foreach (var a in source.Where(a => a.Name is not null && !existing.Contains(a.Name)))
        {
            db.ProjectActivities.Add(new ProjectActivity { ProjectId = toProjectId, Name = a.Name, IsDeleted = false });
            copied++;
        }
        await db.SaveChangesAsync(ct);
        return copied;
    }

    private static string Required(string? s, string field, int max)
    {
        var v = (s ?? "").Trim();
        if (v.Length == 0) throw new BusinessRuleException($"{field} wajib diisi.");
        if (v.Length > max) throw new BusinessRuleException($"{field} maksimal {max} karakter.");
        return v;
    }

    private static string? Optional(string? s, int max) =>
        string.IsNullOrWhiteSpace(s) ? null : (s.Trim().Length > max ? s.Trim()[..max] : s.Trim());
}
