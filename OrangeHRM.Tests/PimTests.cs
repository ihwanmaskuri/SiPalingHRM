using OrangeHRM.Core;
using OrangeHRM.Core.Models;
using OrangeHRM.Core.Services;
using OrangeHRM.Entities;

namespace OrangeHRM.Tests;

public class EmployeeProfileServiceTests
{
    private static (EmployeeProfileService svc, OrangeHRM.Data.OrangeHRMContext db) Create()
    {
        var db = TestDb.Create();
        db.Employees.Add(new Employee { EmpNumber = 3, EmployeeId = "0003", FirstName = "Citra", LastName = "Dewi" });
        db.TerminationReasons.Add(new TerminationReason { Id = 6, Name = "Resigned" });
        db.ReportingMethods.Add(new ReportingMethod { Id = 1, Name = "Direct" });
        db.Skills.Add(new Skill { Id = 1, Name = "C#" });
        db.Languages.Add(new Language { Id = 1, Name = "English" });
        db.Educations.Add(new Education { Id = 1, Name = "Bachelor" });
        db.Locations.Add(new Location { Id = 1, Name = "Jakarta HQ", CountryCode = "ID" });
        db.SaveChanges();
        db.ChangeTracker.Clear();
        return (new EmployeeProfileService(db), db);
    }

    [Fact]
    public async Task EmergencyContacts_SeqNumbering_AndValidation()
    {
        var (svc, db) = Create();
        await using var _ = db;

        await Assert.ThrowsAsync<BusinessRuleException>(() => svc.SaveEmergencyContactAsync(
            new EmergencyContact { EmpNumber = 2, Name = "Ibu", Relationship = "Mother" })); // tanpa nomor telepon

        var a = await svc.SaveEmergencyContactAsync(new EmergencyContact { EmpNumber = 2, Name = "Ibu", Relationship = "Mother", MobilePhone = "0811" });
        var b = await svc.SaveEmergencyContactAsync(new EmergencyContact { EmpNumber = 2, Name = "Ayah", Relationship = "Father", HomePhone = "021" });
        Assert.Equal(1m, a.SeqNo);
        Assert.Equal(2m, b.SeqNo);

        await svc.SaveEmergencyContactAsync(new EmergencyContact { EmpNumber = 2, SeqNo = 1, Name = "Ibu Kandung", Relationship = "Mother", MobilePhone = "0812" });
        var list = await svc.GetEmergencyContactsAsync(2);
        Assert.Equal("Ibu Kandung", list[0].Name);

        Assert.True(await svc.DeleteEmergencyContactAsync(2, 1));
        Assert.Single(await svc.GetEmergencyContactsAsync(2));
    }

    [Fact]
    public async Task Dependent_OtherRequiresRelationship()
    {
        var (svc, db) = Create();
        await using var _ = db;
        await Assert.ThrowsAsync<BusinessRuleException>(() => svc.SaveDependentAsync(new Dependent { EmpNumber = 2, Name = "X", RelationshipType = "other" }));
        var d = await svc.SaveDependentAsync(new Dependent { EmpNumber = 2, Name = "Anak", RelationshipType = "CHILD" });
        Assert.Equal(Dependent.Child, d.RelationshipType);
        Assert.Null(d.Relationship);
    }

    [Fact]
    public async Task Contact_RejectsDuplicateEmail()
    {
        var (svc, db) = Create();
        await using var _ = db;
        await svc.SaveContactAsync(2, new ContactInput { WorkEmail = "budi@x.id", City = "Bandung" });
        await Assert.ThrowsAsync<BusinessRuleException>(() => svc.SaveContactAsync(3, new ContactInput { OtherEmail = "budi@x.id" }));
        Assert.Equal("Bandung", (await svc.GetContactAsync(2)).City);
    }

    [Fact]
    public async Task Job_SavesLocationAndContract_TerminateAndActivate()
    {
        var (svc, db) = Create();
        await using var _ = db;

        await svc.SaveJobAsync(2, new JobInput { LocationId = 1, ContractStart = new DateTime(2026, 1, 1), ContractEnd = new DateTime(2026, 12, 31) });
        var job = await svc.GetJobAsync(2);
        Assert.Equal(1, job.Job.LocationId);
        Assert.Equal(new DateTime(2026, 12, 31), job.Job.ContractEnd);

        await svc.TerminateAsync(2, new TerminationInput { ReasonId = 6, Date = new DateTime(2026, 12, 1), Note = "Resign" });
        Assert.NotNull(db.Employees.Single(e => e.EmpNumber == 2).TerminationId);
        await Assert.ThrowsAsync<BusinessRuleException>(() => svc.TerminateAsync(2, new TerminationInput { ReasonId = 6, Date = DateTime.Today }));

        await svc.ActivateAsync(2);
        Assert.Null(db.Employees.Single(e => e.EmpNumber == 2).TerminationId);
        Assert.Empty(db.EmpTerminations);
    }

    [Fact]
    public async Task ReportTo_PreventsSelfAndCycles()
    {
        var (svc, db) = Create();
        await using var _ = db;

        await svc.AddReportToAsync(1, 2, 1);   // 1 atasan 2
        await svc.AddReportToAsync(2, 3, 1);   // 2 atasan 3
        await Assert.ThrowsAsync<BusinessRuleException>(() => svc.AddReportToAsync(3, 1, 1)); // siklus
        await Assert.ThrowsAsync<BusinessRuleException>(() => svc.AddReportToAsync(2, 2, 1)); // diri sendiri

        var info = await svc.GetReportToAsync(2);
        Assert.Equal(1, info.Supervisors.Single().EmpNumber);
        Assert.Equal(3, info.Subordinates.Single().EmpNumber);
        Assert.True(await svc.RemoveReportToAsync(1, 2));
    }

    [Fact]
    public async Task Qualifications_Upsert()
    {
        var (svc, db) = Create();
        await using var _ = db;

        await svc.SaveSkillAsync(new EmpSkill { EmpNumber = 2, SkillId = 1, YearsOfExperience = 3 });
        await svc.SaveSkillAsync(new EmpSkill { EmpNumber = 2, SkillId = 1, YearsOfExperience = 5, Comments = "senior" }); // update
        var skills = await svc.GetSkillsAsync(2);
        Assert.Single(skills);
        Assert.Equal(5m, skills[0].YearsOfExperience);

        await svc.SaveLanguageAsync(new EmpLanguage { EmpNumber = 2, LanguageId = 1, Fluency = 1, Competency = 3 });
        await svc.SaveLanguageAsync(new EmpLanguage { EmpNumber = 2, LanguageId = 1, Fluency = 2, Competency = 2 });
        Assert.Equal(2, (await svc.GetLanguagesAsync(2)).Count);
        await Assert.ThrowsAsync<BusinessRuleException>(() => svc.SaveLanguageAsync(new EmpLanguage { EmpNumber = 2, LanguageId = 1, Fluency = 9 }));

        var edu = await svc.SaveEducationAsync(new EmpEducation { EmpNumber = 2, EducationId = 1, Institute = "ITB", Year = 2015 });
        Assert.True(edu.Id > 0);
        await Assert.ThrowsAsync<BusinessRuleException>(() => svc.SaveEducationAsync(new EmpEducation { EmpNumber = 2, EducationId = 1, Year = 1800 }));

        var w = await svc.SaveWorkExperienceAsync(new WorkExperience { EmpNumber = 2, Employer = "PT A", JobTitle = "Dev" });
        Assert.Equal(1m, w.SeqNo);
    }
}
