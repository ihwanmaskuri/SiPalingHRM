using OrangeHRM.Core;
using OrangeHRM.Core.Services;
using OrangeHRM.Entities;

namespace OrangeHRM.Tests;

public class SubunitTreeTests
{
    /// <summary>Contoh data rusak seperti di db_orangehrm: root lft=1 rgt=2, anak-anak memakai lft/rgt sendiri.</summary>
    private static List<Subunit> BrokenData() => new()
    {
        new() { Id = 1, Name = "OrangeHRM", Lft = 1, Rgt = 2, Level = 0 },
        new() { Id = 2, Name = "Administration", Lft = 1, Rgt = 10, Level = 1 },
        new() { Id = 7, Name = "Front Office", Lft = 2, Rgt = 3, Level = 2 },
        new() { Id = 3, Name = "Finance", Lft = 11, Rgt = 22, Level = 1 },
        new() { Id = 9, Name = "Accounts Payable", Lft = 12, Rgt = 13, Level = 2 },
        new() { Id = 14, Name = "Software Dev", Lft = 32, Rgt = 43, Level = 2 },   // induk (IT) hilang -> root
        new() { Id = 17, Name = "Frontend", Lft = 33, Rgt = 34, Level = 3 },
    };

    [Fact]
    public void Build_InfersParents_AndRenumberMakesValidNestedSet()
    {
        var data = BrokenData();
        var tree = SubunitTree.Build(data);

        Assert.Equal(2, tree.Find(7)!.Parent!.Unit.Id);
        Assert.Equal(1, tree.Find(14)!.Parent!.Unit.Id);   // induk level 1 tidak ditemukan -> root
        Assert.Equal(3, tree.Find(9)!.Parent!.Unit.Id);
        Assert.Equal(14, tree.Find(17)!.Parent!.Unit.Id);

        tree.Renumber();
        var root = data.Single(s => s.Id == 1);
        Assert.Equal(1, root.Lft);
        Assert.Equal(data.Count * 2, root.Rgt);
        // Setiap anak berada di dalam interval induknya
        foreach (var n in tree.InOrder().Where(n => n.Parent is not null))
            Assert.True(n.Parent!.Unit.Lft < n.Unit.Lft && n.Unit.Rgt < n.Parent.Unit.Rgt);
        // Software Dev (14) tidak punya induk level 1 sehingga ditempel ke root -> level 1,
        // maka anaknya Frontend (17) menjadi level 2 setelah renumber.
        Assert.Equal(1, data.Single(s => s.Id == 14).Level);
        Assert.Equal(2, data.Single(s => s.Id == 17).Level);
    }

    [Fact]
    public async Task Add_And_Delete_KeepTreeConsistent()
    {
        await using var db = TestDb.Create();
        db.Subunits.RemoveRange(db.Subunits);
        db.Subunits.AddRange(BrokenData());
        await db.SaveChangesAsync();
        var svc = new OrganizationService(db);

        var unit = await svc.AddSubunitAsync(3, "Tax", "FIN-TAX", null);
        var tree = await svc.GetSubunitTreeAsync();
        Assert.Equal(3, tree.Single(n => n.Id == unit.Id).ParentId);
        Assert.Equal(2, tree.Single(n => n.Id == unit.Id).Level);

        await Assert.ThrowsAsync<BusinessRuleException>(() => svc.AddSubunitAsync(3, "tax", null, null)); // nama sama di level yang sama
        await Assert.ThrowsAsync<BusinessRuleException>(() => svc.DeleteSubunitAsync(1));                   // root

        db.Employees.Find(2)!.SubunitId = 17;
        await db.SaveChangesAsync();
        await Assert.ThrowsAsync<BusinessRuleException>(() => svc.DeleteSubunitAsync(14));                 // masih ada employee

        await svc.DeleteSubunitAsync(3);                                                                     // Finance + anak-anaknya
        Assert.DoesNotContain(db.Subunits, s => s.Id is 3 or 9 || s.Id == unit.Id);
        Assert.Equal(1, db.Subunits.Single(s => s.Id == 1).Lft);
    }
}

public class LookupAndShiftTests
{
    [Fact]
    public async Task Lookup_Save_RejectsDuplicate_AndUpdates()
    {
        await using var db = TestDb.Create();
        var svc = new LookupService<Skill>(db);

        var s = await svc.SaveAsync(0, "  C# ", "Bahasa pemrograman");
        Assert.Equal("C#", s.Name);
        Assert.Equal("Bahasa pemrograman", s.Description);
        await Assert.ThrowsAsync<BusinessRuleException>(() => svc.SaveAsync(0, "C#"));

        await svc.SaveAsync(s.Id, "C# .NET");
        Assert.Equal("C# .NET", (await svc.GetAsync(s.Id))!.Name);
        Assert.True(await svc.DeleteAsync(s.Id));
        Assert.Empty(await svc.GetAllAsync());
    }

    [Theory]
    [InlineData("09:00", "17:00", 8)]
    [InlineData("22:00", "06:00", 8)]    // shift malam melewati tengah malam
    [InlineData("08:30", "12:45", 4.25)]
    public void WorkShift_Hours(string from, string to, decimal expected) =>
        Assert.Equal(expected, WorkShiftService.CalculateHours(TimeSpan.Parse(from), TimeSpan.Parse(to)));

    [Fact]
    public async Task PayGradeCurrency_ValidatesRange()
    {
        await using var db = TestDb.Create();
        var grade = await new LookupService<PayGrade>(db).SaveAsync(0, "Grade A");
        var svc = new PayGradeService(db);

        await Assert.ThrowsAsync<BusinessRuleException>(() => svc.SaveCurrencyAsync(grade.Id, "IDR", 10_000_000, 5_000_000));
        await svc.SaveCurrencyAsync(grade.Id, "IDR", 5_000_000, 10_000_000);
        await svc.SaveCurrencyAsync(grade.Id, "IDR", 6_000_000, 12_000_000); // update baris yang sama
        var loaded = await svc.GetWithCurrenciesAsync(grade.Id);
        Assert.Single(loaded!.Currencies);
        Assert.Equal(12_000_000d, loaded.Currencies[0].MaxSalary);
    }
}
