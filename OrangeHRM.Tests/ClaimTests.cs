using OrangeHRM.Core;
using OrangeHRM.Core.Services;
using OrangeHRM.Entities;

namespace OrangeHRM.Tests;

public class ClaimTests
{
    /// <summary>Workflow 7 persis seperti di db_orangehrm.</summary>
    private static readonly (string State, string Role, int Action, string Result)[] Workflow =
    {
        ("INITIATED", "ESS USER", 1, "SUBMITTED"), ("INITIATED", "ESS USER", 4, "CANCELLED"), ("SUBMITTED", "ESS USER", 4, "CANCELLED"),
        ("REJECTED", "ESS USER", 1, "SUBMITTED"), ("INITIATED", "ADMIN", 1, "PAID"), ("APPROVED", "ADMIN", 5, "REJECTED"),
        ("SUBMITTED", "ADMIN", 2, "PAID"), ("SUBMITTED", "ADMIN", 5, "REJECTED"), ("APPROVED", "ADMIN", 3, "PAID"),
        ("INITIATED", "SUPERVISOR", 1, "APPROVED"), ("SUBMITTED", "SUPERVISOR", 2, "APPROVED"), ("SUBMITTED", "SUPERVISOR", 5, "REJECTED"),
    };

    private static async Task<(ClaimService Svc, int EventId, int TypeId)> SetupAsync(OrangeHRM.Data.OrangeHRMContext db)
    {
        foreach (var w in Workflow)
            db.WorkflowStateMachines.Add(new WorkflowStateMachine { Workflow = "7", State = w.State, Role = w.Role, Action = w.Action.ToString(), ResultingState = w.Result });
        await db.SaveChangesAsync();
        var svc = new ClaimService(db);
        var ev = await svc.SaveEventAsync(0, "Perjalanan Dinas", null, true, 1);
        var type = await svc.SaveExpenseTypeAsync(0, "Transport", null, true, 1);
        return (svc, ev.Id, type.Id);
    }

    [Fact]
    public async Task Types_Unique_And_SoftDelete()
    {
        await using var db = TestDb.Create();
        var (svc, ev, type) = await SetupAsync(db);
        await Assert.ThrowsAsync<BusinessRuleException>(() => svc.SaveEventAsync(0, " Perjalanan Dinas ", null, true, 1));
        await svc.SaveEventAsync(ev, "Training", "Pelatihan", false, 1);
        Assert.Empty(await svc.GetEventsAsync(activeOnly: true));
        Assert.Equal(1, await svc.DeleteExpenseTypesAsync(new[] { type }));
        Assert.Empty(await svc.GetExpenseTypesAsync());
        Assert.True(db.ExpenseTypes.Find(type)!.IsDeleted);
    }

    [Fact]
    public async Task Ess_Submit_Supervisor_Approve_Admin_Pay()
    {
        await using var db = TestDb.Create();
        var (svc, ev, type) = await SetupAsync(db);

        await Assert.ThrowsAsync<BusinessRuleException>(() => svc.CreateClaimAsync(2, ev, "XXX", null, 2));     // currency
        var c = await svc.CreateClaimAsync(2, ev, "IDR", "Ke Surabaya", 2);
        Assert.Equal(ClaimStatus.Initiated, c.Status);
        Assert.Matches(@"^\d{8}\d{7}$", c.ReferenceId);

        var ess = new[] { ClaimRole.Ess };
        Assert.Equal(new[] { 1, 4 }, await svc.GetAllowedActionsAsync(c.Id, ess));
        await Assert.ThrowsAsync<BusinessRuleException>(() => svc.PerformActionAsync(c.Id, ClaimAction.Submit, ess));   // belum ada expense

        await Assert.ThrowsAsync<BusinessRuleException>(() => svc.SaveExpenseAsync(c.Id, 0, new ExpenseInput(type, DateTime.Today, 0, null)));
        await svc.SaveExpenseAsync(c.Id, 0, new ExpenseInput(type, new DateTime(2026, 11, 2), 150_000m, "Taksi"));
        var x2 = await svc.SaveExpenseAsync(c.Id, 0, new ExpenseInput(type, new DateTime(2026, 11, 3), 50_000.555m, null));
        await svc.AddAttachmentAsync(c.Id, new UploadedFile("nota.pdf", "application/pdf", new byte[] { 1, 2 }), "Nota", 2);
        await svc.AddAttachmentAsync(c.Id, new UploadedFile("nota2.pdf", "application/pdf", new byte[] { 3 }), null, 2);
        Assert.Equal(2L, db.ClaimAttachments.Max(a => a.AttachId));

        var d = (await svc.GetClaimAsync(c.Id))!;
        Assert.Equal(200_000.56m, d.Total);
        Assert.Equal(2, d.Attachments.Count);

        Assert.Equal(ClaimStatus.Submitted, await svc.PerformActionAsync(c.Id, ClaimAction.Submit, ess));
        await Assert.ThrowsAsync<BusinessRuleException>(() => svc.DeleteExpensesAsync(c.Id, new[] { x2.Id }));            // terkunci
        await Assert.ThrowsAsync<BusinessRuleException>(() => svc.PerformActionAsync(c.Id, ClaimAction.Approve, ess));    // ESS tidak bisa approve

        Assert.Equal(ClaimStatus.Approved, await svc.PerformActionAsync(c.Id, ClaimAction.Approve, new[] { ClaimRole.Supervisor }));
        Assert.Equal(new[] { 3, 5 }, await svc.GetAllowedActionsAsync(c.Id, new[] { ClaimRole.Admin }));
        Assert.Equal(ClaimStatus.Paid, await svc.PerformActionAsync(c.Id, ClaimAction.Pay, new[] { ClaimRole.Admin }));
        Assert.Empty(await svc.GetAllowedActionsAsync(c.Id, new[] { ClaimRole.Ess, ClaimRole.Admin }));

        var list = await svc.SearchClaimsAsync(new ClaimSearch { Status = ClaimStatus.Paid }, new[] { 2 });
        Assert.Equal(200_000.56m, Assert.Single(list).Amount);
        Assert.Empty(await svc.SearchClaimsAsync(new ClaimSearch(), new[] { 1 }));
    }

    [Fact]
    public async Task Reject_Then_Resubmit_And_OwnRolePriority()
    {
        await using var db = TestDb.Create();
        var (svc, ev, type) = await SetupAsync(db);
        var c = await svc.CreateClaimAsync(1, ev, "IDR", null, 1);
        await svc.SaveExpenseAsync(c.Id, 0, new ExpenseInput(type, DateTime.Today, 10m, null));

        // Admin yang mengajukan claim sendiri: role ESS didahulukan → SUBMITTED (bukan langsung PAID)
        var own = new[] { ClaimRole.Ess, ClaimRole.Admin };
        Assert.Equal(ClaimStatus.Submitted, await svc.PerformActionAsync(c.Id, ClaimAction.Submit, own));
        Assert.Equal(ClaimStatus.Rejected, await svc.PerformActionAsync(c.Id, ClaimAction.Reject, new[] { ClaimRole.Admin }));

        await svc.SaveExpenseAsync(c.Id, 0, new ExpenseInput(type, DateTime.Today, 5m, "revisi"));        // boleh diubah setelah ditolak
        Assert.Equal(ClaimStatus.Submitted, await svc.PerformActionAsync(c.Id, ClaimAction.Submit, new[] { ClaimRole.Ess }));
        Assert.Equal(ClaimStatus.Cancelled, await svc.PerformActionAsync(c.Id, ClaimAction.Cancel, new[] { ClaimRole.Ess }));

        // Assign claim oleh Admin: Submit langsung PAID (sesuai workflow OrangeHRM)
        var a = await svc.CreateClaimAsync(2, ev, "IDR", null, 1);
        await svc.SaveExpenseAsync(a.Id, 0, new ExpenseInput(type, DateTime.Today, 7m, null));
        Assert.Equal(ClaimStatus.Paid, await svc.PerformActionAsync(a.Id, ClaimAction.Submit, new[] { ClaimRole.Admin }));
    }
}
