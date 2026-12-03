using Microsoft.EntityFrameworkCore;
using OrangeHRM.Data;
using OrangeHRM.Entities;

namespace OrangeHRM.Core.Services;

public record LocationListItem(int Id, string Name, string? City, string CountryCode, string? CountryName, string? Phone, int EmployeeCount);

/// <summary>Node struktur organisasi beserta induknya (dihitung dari nested set).</summary>
public record SubunitNode(int Id, string Name, string? UnitId, string? Description, int Level, int? ParentId, int EmployeeCount);

public interface IOrganizationService
{
    // ---- Location ----
    Task<List<LocationListItem>> GetLocationsAsync(string? name = null, string? city = null, string? countryCode = null, CancellationToken ct = default);
    Task<Location?> GetLocationAsync(int id, CancellationToken ct = default);
    Task<Location> SaveLocationAsync(Location input, CancellationToken ct = default);
    Task<bool> DeleteLocationAsync(int id, CancellationToken ct = default);
    Task<List<Country>> GetCountriesAsync(CancellationToken ct = default);
    Task<List<Province>> GetProvincesAsync(string countryCode, CancellationToken ct = default);

    // ---- Struktur organisasi (ohrm_subunit, nested set) ----
    Task<List<SubunitNode>> GetSubunitTreeAsync(CancellationToken ct = default);
    Task<Subunit> AddSubunitAsync(int parentId, string name, string? unitId, string? description, CancellationToken ct = default);
    Task UpdateSubunitAsync(int id, string name, string? unitId, string? description, CancellationToken ct = default);
    /// <summary>Hapus unit beserta seluruh sub-unitnya; ditolak bila masih ada employee di dalamnya.</summary>
    Task DeleteSubunitAsync(int id, CancellationToken ct = default);
    /// <summary>Hitung ulang lft/rgt/level dari struktur saat ini (perbaikan data nested set yang rusak).</summary>
    Task<int> RepairSubunitTreeAsync(CancellationToken ct = default);
}

public class OrganizationService(OrangeHRMContext db) : IOrganizationService
{
    // ================= Location =================
    public async Task<List<LocationListItem>> GetLocationsAsync(string? name = null, string? city = null, string? countryCode = null, CancellationToken ct = default)
    {
        var q = db.Locations.AsNoTracking().AsQueryable();
        if (!string.IsNullOrWhiteSpace(name)) q = q.Where(l => l.Name.Contains(name.Trim()));
        if (!string.IsNullOrWhiteSpace(city)) q = q.Where(l => l.City != null && l.City.Contains(city.Trim()));
        if (!string.IsNullOrWhiteSpace(countryCode)) q = q.Where(l => l.CountryCode == countryCode);

        var rows = await q
            .OrderBy(l => l.Name)
            .Select(l => new
            {
                l,
                Country = db.Countries.Where(c => c.Code == l.CountryCode).Select(c => c.DisplayName).FirstOrDefault(),
                Employees = db.EmpLocations.Count(e => e.LocationId == l.Id),
            })
            .ToListAsync(ct);
        return rows.Select(r => new LocationListItem(r.l.Id, r.l.Name, r.l.City, r.l.CountryCode, r.Country, r.l.Phone, r.Employees)).ToList();
    }

    public Task<Location?> GetLocationAsync(int id, CancellationToken ct = default) =>
        db.Locations.AsNoTracking().FirstOrDefaultAsync(l => l.Id == id, ct);

    public async Task<Location> SaveLocationAsync(Location input, CancellationToken ct = default)
    {
        var name = input.Name.Trim();
        if (name.Length == 0) throw new BusinessRuleException("Nama lokasi wajib diisi.");
        if (!await db.Countries.AnyAsync(c => c.Code == input.CountryCode, ct)) throw new BusinessRuleException("Negara tidak valid.");
        if (await db.Locations.AnyAsync(l => l.Name == name && l.Id != input.Id, ct))
            throw new BusinessRuleException($"Lokasi '{name}' sudah ada.");

        Location entity;
        if (input.Id == 0)
        {
            entity = new Location();
            db.Locations.Add(entity);
        }
        else
        {
            entity = await db.Locations.FirstOrDefaultAsync(l => l.Id == input.Id, ct) ?? throw new BusinessRuleException("Lokasi tidak ditemukan.");
        }

        entity.Name = name;
        entity.CountryCode = input.CountryCode;
        entity.Province = Clean(input.Province);
        entity.City = Clean(input.City);
        entity.Address = Clean(input.Address);
        entity.ZipCode = Clean(input.ZipCode);
        entity.Phone = Clean(input.Phone);
        entity.Fax = Clean(input.Fax);
        entity.Notes = Clean(input.Notes);
        await db.SaveChangesAsync(ct);
        return entity;
    }

    public async Task<bool> DeleteLocationAsync(int id, CancellationToken ct = default)
    {
        var entity = await db.Locations.FirstOrDefaultAsync(l => l.Id == id, ct);
        if (entity is null) return false;
        if (await db.EmpLocations.AnyAsync(e => e.LocationId == id, ct))
            throw new BusinessRuleException($"Lokasi '{entity.Name}' masih dipakai employee.");
        db.Locations.Remove(entity);
        await db.SaveChangesAsync(ct);
        return true;
    }

    public Task<List<Country>> GetCountriesAsync(CancellationToken ct = default) =>
        db.Countries.AsNoTracking().OrderBy(c => c.DisplayName).ToListAsync(ct);

    public Task<List<Province>> GetProvincesAsync(string countryCode, CancellationToken ct = default) =>
        db.Provinces.AsNoTracking().Where(p => p.CountryCode == countryCode).OrderBy(p => p.Name).ToListAsync(ct);

    private static string? Clean(string? s) => string.IsNullOrWhiteSpace(s) ? null : s.Trim();

    // ================= Subunit (nested set) =================
    public async Task<List<SubunitNode>> GetSubunitTreeAsync(CancellationToken ct = default)
    {
        var all = await db.Subunits.AsNoTracking().ToListAsync(ct);
        var counts = await db.Employees.AsNoTracking()
            .Where(e => e.SubunitId != null && e.PurgedAt == null && e.TerminationId == null)
            .GroupBy(e => e.SubunitId!.Value)
            .Select(g => new { g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.Key, x => x.Count, ct);

        var tree = SubunitTree.Build(all);
        return tree.InOrder()
            .Select(n => new SubunitNode(n.Unit.Id, n.Unit.Name, n.Unit.UnitId, n.Unit.Description, n.Depth, n.Parent?.Unit.Id,
                counts.GetValueOrDefault(n.Unit.Id)))
            .ToList();
    }

    public async Task<Subunit> AddSubunitAsync(int parentId, string name, string? unitId, string? description, CancellationToken ct = default)
    {
        var all = await db.Subunits.ToListAsync(ct);
        var tree = SubunitTree.Build(all);
        var parent = tree.Find(parentId) ?? throw new BusinessRuleException("Unit induk tidak ditemukan.");
        var n = ValidateName(name, parent.Children.Select(c => c.Unit.Name));
        await EnsureUniqueUnitIdAsync(unitId, 0, ct);

        var unit = new Subunit { Name = n, UnitId = Clean(unitId), Description = Clean(description) };
        db.Subunits.Add(unit);
        parent.Children.Add(new SubunitTree.Node(unit, parent));
        tree.Renumber();                    // lft/rgt/level seluruh pohon dihitung ulang -> selalu konsisten
        await db.SaveChangesAsync(ct);      // satu SaveChanges = satu transaksi
        return unit;
    }

    public async Task UpdateSubunitAsync(int id, string name, string? unitId, string? description, CancellationToken ct = default)
    {
        var all = await db.Subunits.ToListAsync(ct);
        var tree = SubunitTree.Build(all);
        var node = tree.Find(id) ?? throw new BusinessRuleException("Unit tidak ditemukan.");
        var siblings = node.Parent?.Children.Where(c => c != node).Select(c => c.Unit.Name) ?? Enumerable.Empty<string>();
        node.Unit.Name = ValidateName(name, siblings);
        await EnsureUniqueUnitIdAsync(unitId, id, ct);
        node.Unit.UnitId = Clean(unitId);
        node.Unit.Description = Clean(description);
        await db.SaveChangesAsync(ct);
    }

    public async Task DeleteSubunitAsync(int id, CancellationToken ct = default)
    {
        var all = await db.Subunits.ToListAsync(ct);
        var tree = SubunitTree.Build(all);
        var node = tree.Find(id) ?? throw new BusinessRuleException("Unit tidak ditemukan.");
        if (node.Parent is null) throw new BusinessRuleException("Unit paling atas (organisasi) tidak bisa dihapus.");

        var ids = node.Descendants().Select(d => d.Unit.Id).Append(id).ToList();
        if (await db.Employees.AnyAsync(e => e.SubunitId != null && ids.Contains(e.SubunitId.Value), ct))
            throw new BusinessRuleException($"'{node.Unit.Name}' (atau sub-unitnya) masih memiliki employee.");

        node.Parent.Children.Remove(node);
        db.Subunits.RemoveRange(all.Where(s => ids.Contains(s.Id)));
        tree.Renumber();
        await db.SaveChangesAsync(ct);
    }

    public async Task<int> RepairSubunitTreeAsync(CancellationToken ct = default)
    {
        var all = await db.Subunits.ToListAsync(ct);
        SubunitTree.Build(all).Renumber();
        return await db.SaveChangesAsync(ct);
    }

    private static string ValidateName(string name, IEnumerable<string> siblingNames)
    {
        var n = (name ?? string.Empty).Trim();
        if (n.Length is 0 or > 100) throw new BusinessRuleException("Nama unit wajib diisi (maks. 100 karakter).");
        if (siblingNames.Any(s => string.Equals(s, n, StringComparison.OrdinalIgnoreCase)))
            throw new BusinessRuleException($"Sudah ada unit '{n}' pada level yang sama.");
        return n;
    }

    private async Task EnsureUniqueUnitIdAsync(string? unitId, int id, CancellationToken ct)
    {
        var u = Clean(unitId);
        if (u is not null && await db.Subunits.AnyAsync(s => s.UnitId == u && s.Id != id, ct))
            throw new BusinessRuleException($"Unit Id '{u}' sudah dipakai.");
    }
}

/// <summary>
/// Pohon ohrm_subunit di memori. Induk tiap unit dicari dari interval lft/rgt (unit lain dengan level
/// tepat satu di atasnya yang intervalnya memuat unit tsb); unit level 1 tanpa induk ditempel ke root.
/// Dengan begitu data nested set yang lft/rgt root-nya rusak tetap terbaca benar, lalu
/// <see cref="Renumber"/> menulis ulang lft/rgt/level yang konsisten.
/// </summary>
public sealed class SubunitTree
{
    public sealed class Node(Subunit unit, Node? parent)
    {
        public Subunit Unit { get; } = unit;
        public Node? Parent { get; } = parent;
        public List<Node> Children { get; } = new();
        public int Depth => Parent is null ? 0 : Parent.Depth + 1;

        public IEnumerable<Node> Descendants() => Children.SelectMany(c => c.Descendants().Prepend(c));
    }

    public Node Root { get; }

    private SubunitTree(Node root) => Root = root;

    public static SubunitTree Build(IReadOnlyCollection<Subunit> units)
    {
        if (units.Count == 0) throw new BusinessRuleException("Data struktur organisasi kosong (unit root tidak ada).");

        // Root = level 0 (atau lft terkecil bila level kosong)
        var root = units.Where(u => (u.Level ?? -1) == 0).OrderBy(u => u.Id).FirstOrDefault()
                   ?? units.OrderBy(u => u.Lft ?? int.MaxValue).ThenBy(u => u.Id).First();

        var rootNode = new Node(root, null);
        var nodes = new Dictionary<int, Node> { [root.Id] = rootNode };

        // Urutkan berdasarkan level lalu lft agar induk selalu dibuat sebelum anaknya.
        var rest = units.Where(u => u.Id != root.Id)
            .OrderBy(u => u.Level ?? int.MaxValue).ThenBy(u => u.Lft ?? int.MaxValue).ThenBy(u => u.Id)
            .ToList();

        foreach (var u in rest)
        {
            var parent = rest
                .Where(p => p.Id != u.Id && nodes.ContainsKey(p.Id)
                            && (u.Level is null || p.Level == u.Level - 1)
                            && p.Lft < u.Lft && p.Rgt > u.Rgt)
                .OrderByDescending(p => p.Lft)                  // induk terdekat
                .Select(p => nodes[p.Id])
                .FirstOrDefault() ?? rootNode;

            var node = new Node(u, parent);
            parent.Children.Add(node);
            nodes[u.Id] = node;
        }

        foreach (var n in nodes.Values)
            n.Children.Sort((a, b) => Comparer<int>.Default.Compare(a.Unit.Lft ?? int.MaxValue, b.Unit.Lft ?? int.MaxValue));
        return new SubunitTree(rootNode);
    }

    public Node? Find(int id) => Root.Unit.Id == id ? Root : Root.Descendants().FirstOrDefault(n => n.Unit.Id == id);

    /// <summary>Urutan pre-order (root, lalu anak-anak sesuai urutan).</summary>
    public IEnumerable<Node> InOrder() => Root.Descendants().Prepend(Root);

    /// <summary>Tulis ulang lft/rgt/level dengan penomoran DFS mulai 1.</summary>
    public void Renumber()
    {
        var counter = 1;
        void Visit(Node n, int level)
        {
            n.Unit.Lft = counter++;
            n.Unit.Level = level;
            foreach (var c in n.Children) Visit(c, level + 1);
            n.Unit.Rgt = counter++;
        }
        Visit(Root, 0);
    }
}
