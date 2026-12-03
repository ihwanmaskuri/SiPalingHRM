using Microsoft.AspNetCore.Mvc;
using OrangeHRM.Core;
using OrangeHRM.Core.Security;
using OrangeHRM.Core.Services;
using OrangeHRM.Entities;

namespace OrangeHRM.Api.Controllers;

/// <summary>Claim: events, expense types, claim request, expense, lampiran, alur status (workflow 7).</summary>
[ApiController]
[Route("api/claim")]
public class ClaimController(IClaimService claims, UserAccess access) : ControllerBase
{
    public record TypeRequest(string Name, string? Description, bool Active = true);
    /// <param name="EmpNumber">null = claim untuk diri sendiri; diisi = Assign Claim (Admin/Supervisor).</param>
    /// <param name="EventId">Event aktif.</param>
    /// <param name="CurrencyId">Kode mata uang, mis. IDR.</param>
    /// <param name="Remarks">Keterangan (opsional).</param>
    public record ClaimRequestInput(int? EmpNumber, int EventId, string CurrencyId, string? Remarks);
    /// <param name="Action">1 Submit, 2 Approve, 3 Pay, 4 Cancel, 5 Reject.</param>
    public record ActionRequest(int Action);

    // ================================================================== configuration

    [HttpGet("events"), RequireScreen("viewEvents", "submitClaim", "assignClaim")]
    public Task<List<ClaimTypeItem>> Events(bool activeOnly = false, CancellationToken ct = default) => claims.GetEventsAsync(activeOnly, ct);

    [HttpPost("events"), RequireScreen(ScreenAccess.Create, "saveEvents")]
    public Task<ClaimEvent> AddEvent(TypeRequest r, CancellationToken ct) => claims.SaveEventAsync(0, r.Name, r.Description, r.Active, access.UserId, ct);

    [HttpPut("events/{id:int}"), RequireScreen(ScreenAccess.Update, "saveEvents")]
    public Task<ClaimEvent> UpdateEvent(int id, TypeRequest r, CancellationToken ct) => claims.SaveEventAsync(id, r.Name, r.Description, r.Active, access.UserId, ct);

    [HttpDelete("events"), RequireScreen(ScreenAccess.Create, "saveEvents")]
    public async Task<IActionResult> DeleteEvents([FromQuery] List<int> ids, CancellationToken ct) => Ok(new { deleted = await claims.DeleteEventsAsync(ids, ct) });

    [HttpGet("expense-types"), RequireScreen("viewExpense", "submitClaim", "assignClaim", "viewClaim")]
    public Task<List<ClaimTypeItem>> ExpenseTypes(bool activeOnly = false, CancellationToken ct = default) => claims.GetExpenseTypesAsync(activeOnly, ct);

    [HttpPost("expense-types"), RequireScreen(ScreenAccess.Create, "saveExpense")]
    public Task<ExpenseType> AddExpenseType(TypeRequest r, CancellationToken ct) => claims.SaveExpenseTypeAsync(0, r.Name, r.Description, r.Active, access.UserId, ct);

    [HttpPut("expense-types/{id:int}"), RequireScreen(ScreenAccess.Update, "saveExpense")]
    public Task<ExpenseType> UpdateExpenseType(int id, TypeRequest r, CancellationToken ct) => claims.SaveExpenseTypeAsync(id, r.Name, r.Description, r.Active, access.UserId, ct);

    [HttpDelete("expense-types"), RequireScreen(ScreenAccess.Create, "saveExpense")]
    public async Task<IActionResult> DeleteExpenseTypes([FromQuery] List<int> ids, CancellationToken ct) => Ok(new { deleted = await claims.DeleteExpenseTypesAsync(ids, ct) });

    // ================================================================== requests

    /// <summary>mode=my: claim sendiri; mode=employee: claim employee yang dikelola (Admin: semua).</summary>
    [HttpGet("requests"), RequireScreen("viewClaim", "viewAssignClaim")]
    public async Task<ActionResult<List<ClaimListItem>>> Requests(string? mode, [FromQuery] ClaimSearch search, CancellationToken ct)
    {
        if (mode == "employee")
            return await access.CanAsync("viewAssignClaim") ? await claims.SearchClaimsAsync(search, await access.VisibleEmployeesAsync(includeSelf: false), ct) : Forbid();
        if (access.EmpNumber is not int me || !await access.CanAsync("viewClaim")) return Forbid();
        search.IncludePast = true;
        return await claims.SearchClaimsAsync(search, new[] { me }, ct);
    }

    [HttpPost("requests"), RequireScreen(ScreenAccess.Create, "submitClaim", "assignClaim")]
    public async Task<ActionResult<ClaimRequest>> Create(ClaimRequestInput r, CancellationToken ct)
    {
        int emp;
        if (r.EmpNumber is int target && target != access.EmpNumber)
        {
            if (!await access.CanAsync("assignClaim", ScreenAccess.Create) || !await access.ManagesAsync(target)) return Forbid();
            emp = target;
        }
        else
        {
            if (access.EmpNumber is not int me || !await access.CanAsync("submitClaim", ScreenAccess.Create)) return Forbid();
            emp = me;
        }
        return await claims.CreateClaimAsync(emp, r.EventId, r.CurrencyId, r.Remarks, access.UserId, ct);
    }

    [HttpGet("requests/{id:int}"), RequireScreen("viewClaim", "viewAssignClaim")]
    public async Task<IActionResult> Get(int id, CancellationToken ct)
    {
        var d = await claims.GetClaimAsync(id, ct);
        if (d is null) return NotFound();
        var roles = await RolesAsync(d.Request.EmpNumber);
        if (roles is null) return Forbid();
        return Ok(new { d.Request, d.EmployeeName, d.EventName, d.CurrencyName, d.Expenses, d.Attachments, d.Total,
            AllowedActions = await claims.GetAllowedActionsAsync(id, roles, ct) });
    }

    [HttpPost("requests/{id:int}/actions"), RequireScreen("viewClaim", "viewAssignClaim")]
    public async Task<IActionResult> Action(int id, ActionRequest r, CancellationToken ct)
    {
        var roles = await RolesAsync(await claims.GetOwnerAsync(id, ct));
        if (roles is null) return Forbid();
        return Ok(new { status = await claims.PerformActionAsync(id, r.Action, roles, ct) });
    }

    [HttpPost("requests/{id:int}/expenses"), RequireScreen("viewClaim", "viewAssignClaim")]
    public async Task<ActionResult<ClaimExpense>> AddExpense(int id, ExpenseInput r, CancellationToken ct) =>
        await CanEditAsync(id, ct) ? await claims.SaveExpenseAsync(id, 0, r, ct) : Forbid();

    [HttpPut("requests/{id:int}/expenses/{expenseId:int}"), RequireScreen("viewClaim", "viewAssignClaim")]
    public async Task<ActionResult<ClaimExpense>> UpdateExpense(int id, int expenseId, ExpenseInput r, CancellationToken ct) =>
        await CanEditAsync(id, ct) ? await claims.SaveExpenseAsync(id, expenseId, r, ct) : Forbid();

    [HttpDelete("requests/{id:int}/expenses"), RequireScreen("viewClaim", "viewAssignClaim")]
    public async Task<IActionResult> DeleteExpenses(int id, [FromQuery] List<int> ids, CancellationToken ct)
    {
        if (!await CanEditAsync(id, ct)) return Forbid();
        await claims.DeleteExpensesAsync(id, ids, ct);
        return NoContent();
    }

    [HttpPost("requests/{id:int}/attachments"), RequireScreen("viewClaim", "viewAssignClaim")]
    public async Task<IActionResult> Upload(int id, IFormFile file, [FromForm] string? description, CancellationToken ct)
    {
        if (!await CanEditAsync(id, ct)) return Forbid();
        if (file.Length > ClaimService.MaxAttachmentBytes) throw new BusinessRuleException("Ukuran lampiran maksimal 1 MB.");
        using var ms = new MemoryStream();
        await file.CopyToAsync(ms, ct);
        var a = await claims.AddAttachmentAsync(id, new UploadedFile(file.FileName, file.ContentType, ms.ToArray()), description, access.EmpNumber, ct);
        return Ok(new { id = a.AttachId, a.FileName, a.Size });
    }

    [HttpGet("requests/{id:int}/attachments/{attachId:long}"), RequireScreen("viewClaim", "viewAssignClaim")]
    public async Task<IActionResult> Download(int id, long attachId, CancellationToken ct)
    {
        if (await RolesAsync(await claims.GetOwnerAsync(id, ct)) is null) return Forbid();
        var a = await claims.GetAttachmentAsync(id, attachId, ct);
        return a?.Content is null ? NotFound() : File(a.Content, "application/octet-stream", a.FileName ?? $"attachment-{attachId}");
    }

    [HttpDelete("requests/{id:int}/attachments/{attachId:long}"), RequireScreen("viewClaim", "viewAssignClaim")]
    public async Task<IActionResult> DeleteAttachment(int id, long attachId, CancellationToken ct)
    {
        if (!await CanEditAsync(id, ct)) return Forbid();
        await claims.DeleteAttachmentAsync(id, attachId, ct);
        return NoContent();
    }

    private async Task<List<string>?> RolesAsync(int? owner)
    {
        if (owner is not int emp) return null;
        var roles = new List<string>();
        var mine = emp == access.EmpNumber;
        if (mine) roles.Add(ClaimRole.Ess);
        if (access.IsAdmin) roles.Add(ClaimRole.Admin);
        if (!mine && (await access.SubordinatesAsync()).Contains(emp)) roles.Add(ClaimRole.Supervisor);
        return roles.Count == 0 ? null : roles;
    }

    private async Task<bool> CanEditAsync(int id, CancellationToken ct)
    {
        var roles = await RolesAsync(await claims.GetOwnerAsync(id, ct));
        return roles is not null && (await claims.GetAllowedActionsAsync(id, roles, ct)).Contains(ClaimAction.Submit);
    }
}
