using Microsoft.EntityFrameworkCore;
using OrangeHRM.Data;
using OrangeHRM.Entities;

namespace OrangeHRM.Core.Services;

/// <summary>
/// CRUD generik untuk master data id + name (Employment Status, Job Category, Nationality,
/// Skill, Education, License, Language, Membership, Pay Grade).
/// </summary>
public interface ILookupService<T> where T : class, INamedLookup, new()
{
    Task<List<T>> GetAllAsync(CancellationToken ct = default);
    Task<T?> GetAsync(int id, CancellationToken ct = default);
    Task<T> SaveAsync(int id, string name, string? description = null, CancellationToken ct = default);
    Task<bool> DeleteAsync(int id, CancellationToken ct = default);
}

public class LookupService<T>(OrangeHRMContext db) : ILookupService<T> where T : class, INamedLookup, new()
{
    private DbSet<T> Set => db.Set<T>();

    public Task<List<T>> GetAllAsync(CancellationToken ct = default) =>
        Set.AsNoTracking().OrderBy(x => x.Name).ToListAsync(ct);

    public Task<T?> GetAsync(int id, CancellationToken ct = default) =>
        Set.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id, ct);

    public async Task<T> SaveAsync(int id, string name, string? description = null, CancellationToken ct = default)
    {
        var n = (name ?? string.Empty).Trim();
        if (n.Length == 0) throw new BusinessRuleException("Nama wajib diisi.");
        var max = MaxNameLength();
        if (n.Length > max) throw new BusinessRuleException($"Nama maksimal {max} karakter.");
        if (await Set.AnyAsync(x => x.Name == n && x.Id != id, ct))
            throw new BusinessRuleException($"'{n}' sudah ada.");

        T entity;
        if (id == 0)
        {
            entity = new T();
            Set.Add(entity);
        }
        else
        {
            entity = await Set.FirstOrDefaultAsync(x => x.Id == id, ct) ?? throw new BusinessRuleException("Data tidak ditemukan.");
        }

        entity.Name = n;
        if (entity is IDescribedLookup d)
            d.Description = string.IsNullOrWhiteSpace(description) ? null : description.Trim();

        await db.SaveChangesAsync(ct);
        return entity;
    }

    /// <summary>
    /// Hapus permanen. Relasi di DB (CASCADE / SET NULL) mengikuti OrangeHRM:
    /// mis. menghapus Skill juga menghapus skill di data employee.
    /// </summary>
    public async Task<bool> DeleteAsync(int id, CancellationToken ct = default)
    {
        var entity = await Set.FirstOrDefaultAsync(x => x.Id == id, ct);
        if (entity is null) return false;
        Set.Remove(entity);
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException)
        {
            throw new BusinessRuleException($"'{entity.Name}' tidak bisa dihapus karena masih dipakai data lain.");
        }
        return true;
    }

    private int MaxNameLength() =>
        db.Model.FindEntityType(typeof(T))?.FindProperty(nameof(INamedLookup.Name))?.GetMaxLength() ?? 100;
}
