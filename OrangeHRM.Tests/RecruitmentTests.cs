using OrangeHRM.Core;
using OrangeHRM.Core.Services;
using OrangeHRM.Entities;

namespace OrangeHRM.Tests;

public class RecruitmentTests
{
    /// <summary>Workflow 2 seperti di db_orangehrm (ADMIN + HIRING MANAGER + INTERVIEWER).</summary>
    private static readonly (string State, string Role, int Action, string Result)[] Workflow =
    {
        ("INITIAL", "ADMIN", 1, "APPLICATION INITIATED"),
        ("APPLICATION INITIATED", "ADMIN", 2, "SHORTLISTED"), ("APPLICATION INITIATED", "ADMIN", 3, "REJECTED"),
        ("SHORTLISTED", "ADMIN", 3, "REJECTED"), ("SHORTLISTED", "ADMIN", 4, "INTERVIEW SCHEDULED"),
        ("INTERVIEW SCHEDULED", "ADMIN", 3, "REJECTED"), ("INTERVIEW SCHEDULED", "ADMIN", 5, "INTERVIEW PASSED"), ("INTERVIEW SCHEDULED", "ADMIN", 6, "INTERVIEW FAILED"),
        ("INTERVIEW PASSED", "ADMIN", 3, "REJECTED"), ("INTERVIEW PASSED", "ADMIN", 4, "INTERVIEW SCHEDULED"), ("INTERVIEW PASSED", "ADMIN", 7, "JOB OFFERED"),
        ("JOB OFFERED", "ADMIN", 3, "REJECTED"), ("JOB OFFERED", "ADMIN", 8, "OFFER DECLINED"), ("JOB OFFERED", "ADMIN", 9, "HIRED"),
        ("INTERVIEW SCHEDULED", "INTERVIEWER", 5, "INTERVIEW PASSED"), ("INTERVIEW SCHEDULED", "INTERVIEWER", 6, "INTERVIEW FAILED"),
    };

    private static async Task<(RecruitmentService Svc, JobVacancy Vacancy)> SetupAsync(OrangeHRM.Data.OrangeHRMContext db)
    {
        foreach (var w in Workflow)
            db.WorkflowStateMachines.Add(new WorkflowStateMachine { Workflow = "2", State = w.State, Role = w.Role, Action = w.Action.ToString(), ResultingState = w.Result });
        var jt = new JobTitle { Title = "Developer" };
        db.JobTitles.Add(jt);
        await db.SaveChangesAsync();
        var svc = new RecruitmentService(db);
        var v = await svc.CreateVacancyAsync(new JobVacancy { Name = "Senior .NET", JobTitleId = jt.Id, HiringManagerId = 1, NumberOfPositions = 2, Status = true });
        return (svc, v);
    }

    private static CandidateInput Input(int? vacancyId) => new()
    {
        FirstName = "Rina", LastName = "Putri", Email = "rina@example.com", VacancyId = vacancyId, Keywords = "csharp, sql", DateOfApplication = new DateTime(2026, 11, 20),
    };

    private static readonly UploadedFile Cv = new("cv.pdf", "application/pdf", new byte[] { 1, 2, 3 });

    [Fact]
    public async Task Vacancy_Update_Close_Delete()
    {
        await using var db = TestDb.Create();
        var (svc, v) = await SetupAsync(db);
        await Assert.ThrowsAsync<BusinessRuleException>(() => svc.CreateVacancyAsync(new JobVacancy { Name = "Senior .NET", JobTitleId = v.JobTitleId, Status = true }));

        v.Name = "Senior .NET Developer";
        await svc.UpdateVacancyAsync(new JobVacancy { Id = v.Id, Name = v.Name, JobTitleId = v.JobTitleId, NumberOfPositions = 3, Status = true });
        Assert.Equal(3, (await svc.GetVacancyAsync(v.Id))!.NumberOfPositions);

        await svc.SetVacancyActiveAsync(v.Id, false);
        Assert.Single(await svc.SearchVacanciesAsync(new VacancySearch { Active = false }));
        await Assert.ThrowsAsync<BusinessRuleException>(() => svc.SaveCandidateAsync(0, Input(v.Id), null, false, 1)); // vacancy closed

        await svc.SetVacancyActiveAsync(v.Id, true);
        await svc.SaveCandidateAsync(0, Input(v.Id), null, false, 1);
        await Assert.ThrowsAsync<BusinessRuleException>(() => svc.DeleteVacanciesAsync(new[] { v.Id }));          // masih ada kandidat
    }

    [Fact]
    public async Task Candidate_Resume_And_Search_Scope()
    {
        await using var db = TestDb.Create();
        var (svc, v) = await SetupAsync(db);

        await Assert.ThrowsAsync<BusinessRuleException>(() => svc.SaveCandidateAsync(0, new CandidateInput { FirstName = "A", LastName = "B", Email = "bukan-email" }, null, false, 1));
        await Assert.ThrowsAsync<BusinessRuleException>(() => svc.SaveCandidateAsync(0, Input(null), new UploadedFile("cv.exe", null, new byte[] { 1 }), false, 1));

        var c = await svc.SaveCandidateAsync(0, Input(v.Id), Cv, false, 2);
        Assert.Equal(3, (await svc.GetResumeAsync(c.Id))!.FileSize);
        var d = (await svc.GetCandidateAsync(c.Id))!;
        Assert.Equal(RecruitmentStatus.ApplicationInitiated, d.Application!.Status);
        Assert.Equal(new[] { RecruitmentAction.Added, RecruitmentAction.AttachVacancy }, d.History.Select(h => h.Action).OrderByDescending(x => x).ToArray());

        // filter & scope
        Assert.Single(await svc.SearchCandidatesAsync(new CandidateSearch { Keywords = "sql" }, null));
        Assert.Empty(await svc.SearchCandidatesAsync(new CandidateSearch { Status = RecruitmentStatus.Hired }, null));
        Assert.Single(await svc.SearchCandidatesAsync(new CandidateSearch(), scopeEmpNumber: 1));   // hiring manager vacancy
        Assert.Single(await svc.SearchCandidatesAsync(new CandidateSearch(), scopeEmpNumber: 2));   // yang menambahkan
        Assert.Empty(await svc.SearchCandidatesAsync(new CandidateSearch(), scopeEmpNumber: 99));

        // lepas vacancy + hapus resume
        await svc.SaveCandidateAsync(c.Id, Input(null), null, removeResume: true, 1);
        d = (await svc.GetCandidateAsync(c.Id))!;
        Assert.Null(d.Application);
        Assert.Null(d.Resume);
        Assert.Contains(d.History, h => h.Action == RecruitmentAction.VacancyRemoved && h.VacancyName == "Senior .NET");

        Assert.Equal(1, await svc.DeleteCandidatesAsync(new[] { c.Id }));
        Assert.Empty(db.JobCandidateHistories);
    }

    [Fact]
    public async Task Workflow_Interview_Offer_Hire_CreatesEmployee()
    {
        await using var db = TestDb.Create();
        var (svc, v) = await SetupAsync(db);
        var c = await svc.SaveCandidateAsync(0, Input(v.Id), Cv, false, 1);
        var admin = new[] { RecruitmentRole.Admin };

        Assert.Equal(new[] { 2, 3 }, await svc.GetAllowedActionsAsync(c.Id, admin));
        await Assert.ThrowsAsync<BusinessRuleException>(() => svc.PerformActionAsync(c.Id, RecruitmentAction.Hire, null, 1, admin));
        await svc.PerformActionAsync(c.Id, RecruitmentAction.Shortlist, "CV bagus", 1, admin);

        await Assert.ThrowsAsync<BusinessRuleException>(() => svc.PerformActionAsync(c.Id, RecruitmentAction.ScheduleInterview, null, 1, admin,
            new InterviewInput("HR", new DateTime(2026, 12, 10), null, Array.Empty<int>())));                       // tanpa interviewer
        await svc.PerformActionAsync(c.Id, RecruitmentAction.ScheduleInterview, null, 1, admin,
            new InterviewInput("Technical", new DateTime(2026, 12, 10), new TimeSpan(10, 0, 0), new[] { 2 }));

        // emp 2 sekarang interviewer → boleh Pass/Fail saja
        var roles2 = await svc.GetWorkflowRolesAsync(c.Id, 2, isAdmin: false);
        Assert.Equal(new[] { RecruitmentRole.Interviewer }, roles2);
        Assert.Equal(new[] { 5, 6 }, await svc.GetAllowedActionsAsync(c.Id, roles2));
        Assert.True(await svc.CanAccessCandidateAsync(c.Id, 2));
        await svc.PerformActionAsync(c.Id, RecruitmentAction.MarkPassed, "lulus", 2, roles2);

        await svc.PerformActionAsync(c.Id, RecruitmentAction.OfferJob, null, 1, admin);
        var before = db.Employees.Count();
        var emp = await svc.PerformActionAsync(c.Id, RecruitmentAction.Hire, null, 1, admin);
        Assert.NotNull(emp);
        Assert.Equal(before + 1, db.Employees.Count());
        var e = db.Employees.Find(emp!.Value)!;
        Assert.Equal("Rina", e.FirstName);
        Assert.Equal("rina@example.com", e.OtherEmail);
        Assert.Equal(v.JobTitleId, e.JobTitleId);

        var d = (await svc.GetCandidateAsync(c.Id))!;
        Assert.Equal(RecruitmentStatus.Hired, d.Application!.Status);
        Assert.Single(d.Interviews);
        Assert.Empty(await svc.GetAllowedActionsAsync(c.Id, admin));
        Assert.Contains(d.History, h => h.Action == RecruitmentAction.ScheduleInterview && h.Interviewers == "Budi Santoso");
        await Assert.ThrowsAsync<BusinessRuleException>(() => svc.SaveCandidateAsync(c.Id, Input(null), null, false, 1)); // vacancy HIRED dikunci

        // vacancy ditutup → tidak ada aksi
        var c2 = await svc.SaveCandidateAsync(0, new CandidateInput { FirstName = "Dodi", LastName = "S", Email = "d@x.id", VacancyId = v.Id }, null, false, 1);
        await svc.SetVacancyActiveAsync(v.Id, false);
        Assert.Empty(await svc.GetAllowedActionsAsync(c2.Id, admin));
    }
}
