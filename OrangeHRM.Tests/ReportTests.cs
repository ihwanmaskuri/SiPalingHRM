using System.Text;
using Microsoft.Extensions.Caching.Memory;
using OrangeHRM.Core;
using OrangeHRM.Core.Models;
using OrangeHRM.Core.Services;
using OrangeHRM.Entities;

namespace OrangeHRM.Tests;

public class PimReportTests
{
    private static (PimReportService svc, OrangeHRM.Data.OrangeHRMContext db) Create()
    {
        var db = TestDb.Create();
        db.Subunits.AddRange(
            new Subunit { Id = 1, Name = "Org", Lft = 1, Rgt = 6, Level = 0 },
            new Subunit { Id = 2, Name = "IT", Lft = 2, Rgt = 5, Level = 1 },
            new Subunit { Id = 3, Name = "Dev", Lft = 3, Rgt = 4, Level = 2 });
        db.JobTitles.Add(new JobTitle { Id = 1, Title = "Programmer" });
        db.Skills.Add(new Skill { Id = 1, Name = "C#" });
        var budi = db.Employees.Find(2)!;
        budi.SubunitId = 3; budi.JobTitleId = 1; budi.Birthday = new DateTime(1990, 1, 1); budi.Gender = 1;
        db.EmpSkills.Add(new EmpSkill { EmpNumber = 2, SkillId = 1, YearsOfExperience = 5, Comments = "" });
        db.EmergencyContacts.AddRange(
            new EmergencyContact { EmpNumber = 2, SeqNo = 1, Name = "Ibu", Relationship = "Mother" },
            new EmergencyContact { EmpNumber = 2, SeqNo = 2, Name = "Ayah", Relationship = "Father" });
        db.Employees.Add(new Employee { EmpNumber = 9, EmployeeId = "0009", FirstName = "Lama", LastName = "Keluar", TerminationId = 99 });
        db.SaveChanges();
        db.ChangeTracker.Clear();
        return (new PimReportService(db, new OrganizationService(db)), db);
    }

    [Fact]
    public async Task SaveAndLoadDefinition_RoundTripsFilters()
    {
        var (svc, db) = Create();
        await using var _ = db;
        var crit = new PimReportCriteria { Include = "all", SubunitId = 2, AgeFrom = 30, AgeTo = 40, JoinedFrom = new DateTime(2020, 1, 1) };
        var r = await svc.SaveDefinitionAsync(new PimReportDefinition(0, "Tim IT", new List<long> { 9, 11, 77, 52 }, new List<int> { 1, 6 }, crit));

        var def = await svc.GetDefinitionAsync(r.Id);
        Assert.NotNull(def);
        Assert.Equal(new long[] { 9, 11, 77, 52 }, def!.FieldIds);
        Assert.Equal("all", def.Criteria.Include);
        Assert.Equal(2, def.Criteria.SubunitId);
        Assert.Equal(30, def.Criteria.AgeFrom);
        Assert.Equal(new DateTime(2020, 1, 1), def.Criteria.JoinedFrom);
        await Assert.ThrowsAsync<BusinessRuleException>(() =>
            svc.SaveDefinitionAsync(new PimReportDefinition(0, "Kosong", new List<long>(), new List<int>(), new PimReportCriteria())));
    }

    [Fact]
    public async Task Run_FiltersAndListColumns()
    {
        var (svc, db) = Create();
        await using var _ = db;

        // Sub unit IT (2) mencakup Dev (3) -> hanya Budi
        var def = new PimReportDefinition(0, "R", new List<long> { 11, 10, 77, 82, 26, 52 }, new List<int>(),
            new PimReportCriteria { SubunitId = 2 });
        var res = await svc.RunAsync(def, "yyyy-MM-dd");
        // Kolom diurutkan per grup (Personal, Emergency, Job, Skills) lalu urutan katalog OrangeHRM
        var row = Assert.Single(res.Rows);
        Assert.Equal(new[] { "Santoso", "Budi", "Ibu\nAyah", "Programmer", "Dev", "C#" }, row);
        Assert.Equal(new[] { "Personal", "Emergency Contacts", "Job", "Skills" }, res.Header.Select(h => h.Name));

        // include: past only
        var past = await svc.RunAsync(def with { Criteria = new PimReportCriteria { Include = "past" } }, "yyyy-MM-dd");
        Assert.Equal("Lama", Assert.Single(past.Rows)[1]);   // kolom 0 = Last Name, kolom 1 = First Name

        // filter skill & umur
        var bySkill = await svc.RunAsync(def with { Criteria = new PimReportCriteria { SkillId = 1, AgeFrom = 30 } }, "yyyy-MM-dd");
        Assert.Single(bySkill.Rows);
        var tooOld = await svc.RunAsync(def with { Criteria = new PimReportCriteria { AgeFrom = 60 } }, "yyyy-MM-dd");
        Assert.Empty(tooOld.Rows);
    }

    [Fact]
    public void Csv_EscapesAndBlocksFormulaInjection()
    {
        var bytes = CsvExport.Build(new[] { "A", "B" }, new[] { new[] { "x, y", "=HYPERLINK(\"evil\")" } });
        var text = Encoding.UTF8.GetString(bytes).TrimStart('﻿');
        Assert.Equal("A,B\r\n\"x, y\",\"'=HYPERLINK(\"\"evil\"\")\"\r\n", text);
    }
}

public class LeaveReportTests
{
    [Fact]
    public async Task ByType_And_ByEmployee()
    {
        await using var db = TestDb.Create();
        var cfg = new ConfigService(db, new MemoryCache(new MemoryCacheOptions()));
        var leave = new LeaveService(db);
        await leave.ApplyAsync(2, new LeaveApplyModel { LeaveTypeId = 1, FromDate = new DateTime(2026, 11, 30), ToDate = new DateTime(2026, 12, 1) }, null);

        var svc = new LeaveReportService(db, new OrganizationService(db), cfg);
        var period = new LeavePeriod(new DateTime(2026, 1, 1), new DateTime(2026, 12, 31));

        var byType = await svc.ByLeaveTypeAsync(1, period, new LeaveReportFilter(), scope: null);
        var budi = byType.Single(r => r.EmpNumber == 2);
        Assert.Equal(12m, budi.Entitled);
        Assert.Equal(2m, budi.Pending);
        Assert.Equal(10m, budi.Balance);
        Assert.Equal(0m, byType.Single(r => r.EmpNumber == 1).Entitled);

        var scoped = await svc.ByLeaveTypeAsync(1, period, new LeaveReportFilter(), scope: new[] { 1 });
        Assert.Single(scoped);

        var byEmp = await svc.ByEmployeeAsync(2, period);
        Assert.Equal("Annual Leave", Assert.Single(byEmp).Name);
    }
}
