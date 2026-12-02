using System.Text;
using OrangeHRM.Core;
using OrangeHRM.Core.Services;
using OrangeHRM.Entities;

namespace OrangeHRM.Tests;

public class EmployeeFileServiceTests
{
    private static readonly byte[] Png = Convert.FromBase64String(
        "iVBORw0KGgoAAAANSUhEUgAAAAIAAAADCAYAAAC56t6BAAAAEklEQVR4nGNgYGD4z8DAwMDAAAAMAAH3d6sAAAAAAElFTkSuQmCC");

    [Fact]
    public async Task Attachments_AddListDelete_WithLimits()
    {
        await using var db = TestDb.Create();
        var svc = new EmployeeFileService(db);

        var a = await svc.AddAttachmentAsync(2, "job", @"C:\fakepath\kontrak.pdf", "application/pdf", new byte[] { 1, 2, 3 }, "Kontrak kerja", 1, "Admin");
        var b = await svc.AddAttachmentAsync(2, "job", "sk.pdf", "application/pdf", new byte[] { 4 }, null, 1, "Admin");
        Assert.Equal(1, a.Id);
        Assert.Equal(2, b.Id);
        Assert.Equal("kontrak.pdf", a.FileName);

        Assert.Equal(2, (await svc.GetAttachmentsAsync(2, "job")).Count);
        Assert.Empty(await svc.GetAttachmentsAsync(2, "personal"));
        Assert.Equal(new byte[] { 1, 2, 3 }, (await svc.GetAttachmentContentAsync(2, 1))!.Content);

        await Assert.ThrowsAsync<BusinessRuleException>(() =>
            svc.AddAttachmentAsync(2, "job", "big.bin", null, new byte[EmployeeFileService.MaxAttachmentBytes + 1], null, null, null));
        await Assert.ThrowsAsync<BusinessRuleException>(() =>
            svc.AddAttachmentAsync(2, "unknown", "x.txt", null, new byte[] { 1 }, null, null, null));

        Assert.True(await svc.DeleteAttachmentAsync(2, 1));
        Assert.Single(await svc.GetAttachmentsAsync(2, "job"));
    }

    [Fact]
    public async Task Photo_ValidatesSignature_AndReadsSize()
    {
        await using var db = TestDb.Create();
        var svc = new EmployeeFileService(db);

        await Assert.ThrowsAsync<BusinessRuleException>(() => svc.SetPhotoAsync(2, "foto.png", Encoding.UTF8.GetBytes("<svg/>")));

        await svc.SetPhotoAsync(2, "foto.png", Png);
        var photo = await svc.GetPhotoAsync(2);
        Assert.Equal("image/png", photo!.ContentType);
        var pic = db.EmpPictures.Single(p => p.EmpNumber == 2);
        Assert.Equal("2", pic.Width);
        Assert.Equal("3", pic.Height);

        Assert.True(await svc.DeletePhotoAsync(2));
        Assert.False(await svc.HasPhotoAsync(2));
    }
}

public class CustomFieldServiceTests
{
    [Fact]
    public async Task Save_Values_AndDeleteClearsEmployees()
    {
        await using var db = TestDb.Create();
        var svc = new CustomFieldService(db);

        var size = await svc.SaveAsync(new CustomField { Name = "Ukuran Baju", Screen = "personal", Type = 1, ExtraData = "S, M ,L" });
        Assert.Equal(1, size.FieldNum);
        Assert.Equal("S,M,L", size.ExtraData);
        var npwp = await svc.SaveAsync(new CustomField { Name = "NPWP", Screen = "personal", Type = 0 });
        Assert.Equal(2, npwp.FieldNum);
        await Assert.ThrowsAsync<BusinessRuleException>(() => svc.SaveAsync(new CustomField { Name = "X", Screen = "personal", Type = 1 })); // dropdown tanpa opsi

        await svc.SaveValuesAsync(2, "personal", new Dictionary<int, string?> { [1] = "M", [2] = "12.345.678.9-012.000" });
        var values = await svc.GetValuesAsync(2, "personal");
        Assert.Equal("M", values[1]);
        await Assert.ThrowsAsync<BusinessRuleException>(() => svc.SaveValuesAsync(2, "personal", new Dictionary<int, string?> { [1] = "XXL" }));

        Assert.True(await svc.DeleteAsync(1));
        Assert.Null(db.Employees.Single(e => e.EmpNumber == 2).Custom1);
        Assert.Equal("12.345.678.9-012.000", db.Employees.Single(e => e.EmpNumber == 2).Custom2);
    }

    [Fact]
    public async Task Max10Fields()
    {
        await using var db = TestDb.Create();
        var svc = new CustomFieldService(db);
        for (var i = 1; i <= CustomField.MaxFields; i++)
            await svc.SaveAsync(new CustomField { Name = "F" + i, Screen = "job", Type = 0 });
        await Assert.ThrowsAsync<BusinessRuleException>(() => svc.SaveAsync(new CustomField { Name = "F11", Screen = "job", Type = 0 }));
    }
}

public class EmployeeImportServiceTests
{
    [Fact]
    public void Parse_HandlesQuotesAndNewlines()
    {
        var rows = EmployeeImportService.Parse("a,b,c\r\n\"x, y\",\"he said \"\"hi\"\"\",\"multi\nline\"\r\n");
        Assert.Equal(2, rows.Count);
        Assert.Equal(new[] { "x, y", "he said \"hi\"", "multi\nline" }, rows[1]);
    }

    [Fact]
    public async Task Import_CreatesValidRows_ReportsInvalid()
    {
        await using var db = TestDb.Create();
        db.Nationalities.Add(new Nationality { Id = 1, Name = "Indonesian" });
        db.Countries.Add(new Country { Code = "ID", Name = "INDONESIA", DisplayName = "Indonesia" });
        db.SaveChanges();
        var svc = new EmployeeImportService(db, new EmployeeService(db));

        var csv = string.Join(",", EmployeeImportService.Columns) + "\n" +
                  "Siti,,Aminah,,,,,Female,Married,Indonesian,1992-03-04,,,Bandung,,,Indonesia,,0812,,siti@x.id,\n" +
                  ",,TanpaNama,,,,,,,,,,,,,,,,,,,\n" +
                  "Rudi,,Hartono,,,,,Pria,,,,,,,,,,,,,,\n" +
                  "Andi,,Wijaya,,,,,,,,31-12-1990,,,,,,,,,,,\n";
        var result = await svc.ImportAsync(new MemoryStream(Encoding.UTF8.GetBytes(csv)));

        Assert.Equal(1, result.Imported);
        Assert.Equal(3, result.Failed);
        Assert.Equal(new[] { 3, 4, 5 }, result.Errors.Select(e => e.Row));
        var siti = db.Employees.Single(e => e.FirstName == "Siti");
        Assert.Equal((short)2, siti.Gender);
        Assert.Equal("ID", siti.CountryCode);
        Assert.Equal(1, siti.NationalityId);
    }
}
