using Microsoft.EntityFrameworkCore;
using OrangeHRM.Data;
using OrangeHRM.Entities;

namespace OrangeHRM.Core.Services;

/// <summary>PIM → Configuration → Custom Fields, dan nilainya per employee.</summary>
public interface ICustomFieldService
{
    Task<List<CustomField>> GetAllAsync(CancellationToken ct = default);
    Task<List<CustomField>> GetByScreenAsync(string screen, CancellationToken ct = default);
    Task<CustomField> SaveAsync(CustomField input, CancellationToken ct = default);
    /// <summary>Hapus definisi dan kosongkan nilainya di semua employee.</summary>
    Task<bool> DeleteAsync(int fieldNum, CancellationToken ct = default);

    Task<Dictionary<int, string?>> GetValuesAsync(int empNumber, string screen, CancellationToken ct = default);
    Task SaveValuesAsync(int empNumber, string screen, IReadOnlyDictionary<int, string?> values, CancellationToken ct = default);
}

public class CustomFieldService(OrangeHRMContext db) : ICustomFieldService
{
    public Task<List<CustomField>> GetAllAsync(CancellationToken ct = default) =>
        db.CustomFields.AsNoTracking().OrderBy(f => f.FieldNum).ToListAsync(ct);

    public Task<List<CustomField>> GetByScreenAsync(string screen, CancellationToken ct = default) =>
        db.CustomFields.AsNoTracking().Where(f => f.Screen == screen).OrderBy(f => f.FieldNum).ToListAsync(ct);

    public async Task<CustomField> SaveAsync(CustomField input, CancellationToken ct = default)
    {
        var name = (input.Name ?? "").Trim();
        if (name.Length is 0 or > 250) throw new BusinessRuleException("Nama field wajib diisi (maks. 250 karakter).");
        if (PimSections.Find(input.Screen) is null) throw new BusinessRuleException("Screen tidak valid.");
        if (input.Type is not (0 or 1)) throw new BusinessRuleException("Type harus Text atau Drop Down.");
        var options = (input.ExtraData ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (input.Type == 1 && options.Length == 0) throw new BusinessRuleException("Drop Down wajib punya pilihan (pisahkan dengan koma).");
        var extra = input.Type == 1 ? string.Join(",", options) : null;
        if (extra?.Length > 250) throw new BusinessRuleException("Daftar pilihan maksimal 250 karakter.");
        if (await db.CustomFields.AnyAsync(f => f.Name == name && f.FieldNum != input.FieldNum, ct))
            throw new BusinessRuleException($"Custom field '{name}' sudah ada.");

        CustomField row;
        if (input.FieldNum == 0)
        {
            var used = await db.CustomFields.Select(f => f.FieldNum).ToListAsync(ct);
            var free = Enumerable.Range(1, CustomField.MaxFields).FirstOrDefault(n => !used.Contains(n));
            if (free == 0) throw new BusinessRuleException($"Maksimal {CustomField.MaxFields} custom field.");
            db.CustomFields.Add(row = new CustomField { FieldNum = free });
        }
        else
        {
            row = await db.CustomFields.FirstOrDefaultAsync(f => f.FieldNum == input.FieldNum, ct)
                  ?? throw new BusinessRuleException("Custom field tidak ditemukan.");
        }
        row.Name = name;
        row.Type = input.Type;
        row.Screen = input.Screen!.ToLowerInvariant();
        row.ExtraData = extra;
        await db.SaveChangesAsync(ct);
        return row;
    }

    public async Task<bool> DeleteAsync(int fieldNum, CancellationToken ct = default)
    {
        var row = await db.CustomFields.FirstOrDefaultAsync(f => f.FieldNum == fieldNum, ct);
        if (row is null) return false;

        // Kosongkan nilai custom{n} di semua employee (sama seperti OrangeHRM)
        var employees = await db.Employees.Where(CustomNotNull(fieldNum)).ToListAsync(ct);
        foreach (var e in employees) e.SetCustom(fieldNum, null);

        db.CustomFields.Remove(row);
        await db.SaveChangesAsync(ct);
        return true;
    }

    public async Task<Dictionary<int, string?>> GetValuesAsync(int empNumber, string screen, CancellationToken ct = default)
    {
        var fields = await GetByScreenAsync(screen, ct);
        var e = await db.Employees.AsNoTracking().FirstOrDefaultAsync(x => x.EmpNumber == empNumber, ct)
                ?? throw new BusinessRuleException("Employee tidak ditemukan.");
        return fields.ToDictionary(f => f.FieldNum, f => e.GetCustom(f.FieldNum));
    }

    public async Task SaveValuesAsync(int empNumber, string screen, IReadOnlyDictionary<int, string?> values, CancellationToken ct = default)
    {
        var fields = await GetByScreenAsync(screen, ct);
        var e = await db.Employees.FirstOrDefaultAsync(x => x.EmpNumber == empNumber && x.PurgedAt == null, ct)
                ?? throw new BusinessRuleException("Employee tidak ditemukan.");

        foreach (var f in fields)
        {
            if (!values.TryGetValue(f.FieldNum, out var raw)) continue;
            var v = string.IsNullOrWhiteSpace(raw) ? null : raw.Trim();
            if (v?.Length > 250) throw new BusinessRuleException($"'{f.Name}' maksimal 250 karakter.");
            if (v is not null && f.Type == 1 && !f.Options.Contains(v))
                throw new BusinessRuleException($"Nilai '{v}' tidak ada di pilihan '{f.Name}'.");
            e.SetCustom(f.FieldNum, v);
        }
        await db.SaveChangesAsync(ct);
    }

    private static System.Linq.Expressions.Expression<Func<Employee, bool>> CustomNotNull(int n) => n switch
    {
        1 => e => e.Custom1 != null, 2 => e => e.Custom2 != null, 3 => e => e.Custom3 != null,
        4 => e => e.Custom4 != null, 5 => e => e.Custom5 != null, 6 => e => e.Custom6 != null,
        7 => e => e.Custom7 != null, 8 => e => e.Custom8 != null, 9 => e => e.Custom9 != null,
        10 => e => e.Custom10 != null,
        _ => throw new ArgumentOutOfRangeException(nameof(n)),
    };
}
