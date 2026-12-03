using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using OrangeHRM.Core;
using OrangeHRM.Core.Security;
using OrangeHRM.Core.Services;
using OrangeHRM.Entities;
using OrangeHRM.Web.Infrastructure;

namespace OrangeHRM.Web.Controllers;

/// <summary>
/// Claim: My Claims (ESS), Employee Claims + Assign Claim (Admin/Supervisor), konfigurasi Events &amp; Expense Types (Admin).
/// Alur status mengikuti ohrm_workflow_state_machine workflow 7.
/// </summary>
public class ClaimController(IClaimService claims, IEmployeeService employees, IPayrollService payroll, UserAccess access) : Controller
{
    // ================================================================== lists

    [RequireScreen("viewClaim")]
    public async Task<IActionResult> My(ClaimSearch search, CancellationToken ct)
    {
        if (access.EmpNumber is not int me) return View("NoEmployee");
        search.EmpNumber = null;
        search.IncludePast = true;
        ViewBag.Mode = "my";
        await LoadSearchAsync(search, false, ct);
        return View("List", await claims.SearchClaimsAsync(search, new[] { me }, ct));
    }

    [RequireScreen("viewAssignClaim")]
    public async Task<IActionResult> Employee(ClaimSearch search, CancellationToken ct)
    {
        ViewBag.Mode = "employee";
        await LoadSearchAsync(search, true, ct);
        return View("List", await claims.SearchClaimsAsync(search, await access.VisibleEmployeesAsync(includeSelf: false), ct));
    }

    // ================================================================== create

    [RequireScreen(ScreenAccess.Create, "submitClaim")]
    public async Task<IActionResult> Submit(CancellationToken ct)
    {
        if (access.EmpNumber is null) return View("NoEmployee");
        await LoadCreateAsync(false, null, ct);
        return View("Create");
    }

    [HttpPost, ValidateAntiForgeryToken, RequireScreen(ScreenAccess.Create, "submitClaim")]
    public async Task<IActionResult> Submit(int eventId, string currencyId, string? remarks, CancellationToken ct)
    {
        if (access.EmpNumber is not int me) return View("NoEmployee");
        var r = await claims.CreateClaimAsync(me, eventId, currencyId, remarks, access.UserId, ct);
        TempData[Alerts.Success] = $"Claim {r.ReferenceId} dibuat. Tambahkan expense lalu Submit.";
        return RedirectToAction(nameof(Detail), new { id = r.Id });
    }

    [RequireScreen(ScreenAccess.Create, "assignClaim")]
    public async Task<IActionResult> Assign(CancellationToken ct)
    {
        await LoadCreateAsync(true, null, ct);
        return View("Create");
    }

    [HttpPost, ValidateAntiForgeryToken, RequireScreen(ScreenAccess.Create, "assignClaim")]
    public async Task<IActionResult> Assign(int empNumber, int eventId, string currencyId, string? remarks, CancellationToken ct)
    {
        if (empNumber == access.EmpNumber || !await access.ManagesAsync(empNumber)) return Forbid();
        var r = await claims.CreateClaimAsync(empNumber, eventId, currencyId, remarks, access.UserId, ct);
        TempData[Alerts.Success] = $"Claim {r.ReferenceId} dibuat untuk employee.";
        return RedirectToAction(nameof(Detail), new { id = r.Id });
    }

    // ================================================================== detail & workflow

    [RequireScreen("viewClaim", "viewAssignClaim")]
    public async Task<IActionResult> Detail(int id, CancellationToken ct)
    {
        var d = await claims.GetClaimAsync(id, ct);
        if (d is null) return NotFound();
        var roles = await RolesAsync(d.Request.EmpNumber);
        if (roles is null) return Forbid();
        var actions = await claims.GetAllowedActionsAsync(id, roles, ct);
        ViewBag.Actions = actions;
        ViewBag.Editable = d.Request.Status is ClaimStatus.Initiated or ClaimStatus.Rejected && actions.Contains(ClaimAction.Submit);
        ViewBag.ExpenseTypes = new SelectList(await claims.GetExpenseTypesAsync(activeOnly: true, ct), "Id", "Name");
        ViewBag.Mine = d.Request.EmpNumber == access.EmpNumber;
        return View(d);
    }

    [HttpPost, ValidateAntiForgeryToken, RequireScreen("viewClaim", "viewAssignClaim")]
    public async Task<IActionResult> Action(int id, int act, CancellationToken ct)
    {
        var roles = await RolesAsync(await claims.GetOwnerAsync(id, ct));
        if (roles is null) return Forbid();
        var status = await claims.PerformActionAsync(id, act, roles, ct);
        TempData[Alerts.Success] = $"Status claim: {status}.";
        return RedirectToAction(nameof(Detail), new { id });
    }

    [HttpPost, ValidateAntiForgeryToken, RequireScreen("viewClaim", "viewAssignClaim")]
    public async Task<IActionResult> SaveExpense(int id, int expenseId, int expenseTypeId, DateTime? date, decimal amount, string? note, CancellationToken ct)
    {
        if (!await CanEditAsync(id, ct)) return Forbid();
        await claims.SaveExpenseAsync(id, expenseId, new ExpenseInput(expenseTypeId, date, amount, note), ct);
        TempData[Alerts.Success] = "Expense disimpan.";
        return RedirectToAction(nameof(Detail), new { id });
    }

    [HttpPost, ValidateAntiForgeryToken, RequireScreen("viewClaim", "viewAssignClaim")]
    public async Task<IActionResult> DeleteExpense(int id, int expenseId, CancellationToken ct)
    {
        if (!await CanEditAsync(id, ct)) return Forbid();
        await claims.DeleteExpensesAsync(id, new[] { expenseId }, ct);
        TempData[Alerts.Success] = "Expense dihapus.";
        return RedirectToAction(nameof(Detail), new { id });
    }

    [HttpPost, ValidateAntiForgeryToken, RequireScreen("viewClaim", "viewAssignClaim")]
    public async Task<IActionResult> Upload(int id, IFormFile? file, string? description, CancellationToken ct)
    {
        if (!await CanEditAsync(id, ct)) return Forbid();
        if (file is null || file.Length == 0) throw new BusinessRuleException("Pilih file lampiran.");
        if (file.Length > ClaimService.MaxAttachmentBytes) throw new BusinessRuleException("Ukuran lampiran maksimal 1 MB.");
        using var ms = new MemoryStream();
        await file.CopyToAsync(ms, ct);
        await claims.AddAttachmentAsync(id, new UploadedFile(file.FileName, file.ContentType, ms.ToArray()), description, access.EmpNumber, ct);
        TempData[Alerts.Success] = "Lampiran ditambahkan.";
        return RedirectToAction(nameof(Detail), new { id });
    }

    [HttpPost, ValidateAntiForgeryToken, RequireScreen("viewClaim", "viewAssignClaim")]
    public async Task<IActionResult> DeleteAttachment(int id, long attachId, CancellationToken ct)
    {
        if (!await CanEditAsync(id, ct)) return Forbid();
        await claims.DeleteAttachmentAsync(id, attachId, ct);
        TempData[Alerts.Success] = "Lampiran dihapus.";
        return RedirectToAction(nameof(Detail), new { id });
    }

    [RequireScreen("viewClaim", "viewAssignClaim")]
    public async Task<IActionResult> Attachment(int id, long attachId, CancellationToken ct)
    {
        if (await RolesAsync(await claims.GetOwnerAsync(id, ct)) is null) return Forbid();
        var a = await claims.GetAttachmentAsync(id, attachId, ct);
        if (a?.Content is null) return NotFound();
        return File(a.Content, "application/octet-stream", a.FileName ?? $"attachment-{attachId}");
    }

    // ================================================================== configuration

    [RequireScreen("viewEvents")]
    public async Task<IActionResult> Events(CancellationToken ct)
    {
        ViewBag.Kind = "events";
        ViewBag.CanSave = await access.CanAsync("saveEvents", ScreenAccess.Create);
        return View("Types", await claims.GetEventsAsync(ct: ct));
    }

    [HttpPost, ValidateAntiForgeryToken, RequireScreen(ScreenAccess.Create, "saveEvents")]
    public async Task<IActionResult> SaveEvent(int id, string name, string? description, bool active, CancellationToken ct)
    {
        await claims.SaveEventAsync(id, name, description, active, access.UserId, ct);
        TempData[Alerts.Success] = "Event disimpan.";
        return RedirectToAction(nameof(Events));
    }

    [HttpPost, ValidateAntiForgeryToken, RequireScreen(ScreenAccess.Create, "saveEvents")]
    public async Task<IActionResult> DeleteEvents(List<int> ids, CancellationToken ct)
    {
        TempData[Alerts.Success] = $"{await claims.DeleteEventsAsync(ids, ct)} event dihapus.";
        return RedirectToAction(nameof(Events));
    }

    [RequireScreen("viewExpense")]
    public async Task<IActionResult> ExpenseTypes(CancellationToken ct)
    {
        ViewBag.Kind = "expense";
        ViewBag.CanSave = await access.CanAsync("saveExpense", ScreenAccess.Create);
        return View("Types", await claims.GetExpenseTypesAsync(ct: ct));
    }

    [HttpPost, ValidateAntiForgeryToken, RequireScreen(ScreenAccess.Create, "saveExpense")]
    public async Task<IActionResult> SaveExpenseType(int id, string name, string? description, bool active, CancellationToken ct)
    {
        await claims.SaveExpenseTypeAsync(id, name, description, active, access.UserId, ct);
        TempData[Alerts.Success] = "Expense type disimpan.";
        return RedirectToAction(nameof(ExpenseTypes));
    }

    [HttpPost, ValidateAntiForgeryToken, RequireScreen(ScreenAccess.Create, "saveExpense")]
    public async Task<IActionResult> DeleteExpenseTypes(List<int> ids, CancellationToken ct)
    {
        TempData[Alerts.Success] = $"{await claims.DeleteExpenseTypesAsync(ids, ct)} expense type dihapus.";
        return RedirectToAction(nameof(ExpenseTypes));
    }

    // ================================================================== helpers

    /// <summary>
    /// Role workflow terhadap claim milik employee ini, urut prioritas. null = tidak boleh melihat.
    /// Milik sendiri → ESS USER; Admin → ADMIN; atasan → SUPERVISOR.
    /// </summary>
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

    private async Task LoadSearchAsync(ClaimSearch search, bool withEmployees, CancellationToken ct)
    {
        ViewBag.Search = search;
        ViewBag.Events = new SelectList(await claims.GetEventsAsync(ct: ct), "Id", "Name", search.EventId);
        ViewBag.CanSubmit = await access.CanAsync("submitClaim", ScreenAccess.Create) && access.EmpNumber is not null;
        ViewBag.CanAssign = await access.CanAsync("assignClaim", ScreenAccess.Create);
        if (withEmployees)
            ViewBag.Employees = new SelectList((await employees.GetAllAsync(includePast: true, ct: ct, onlyEmpNumbers: await access.VisibleEmployeesAsync(includeSelf: false)))
                .Select(e => new { e.EmpNumber, Name = e.FullName }), "EmpNumber", "Name", search.EmpNumber);
    }

    private async Task LoadCreateAsync(bool assign, int? empNumber, CancellationToken ct)
    {
        ViewBag.Assign = assign;
        ViewBag.Events = new SelectList(await claims.GetEventsAsync(activeOnly: true, ct), "Id", "Name");
        ViewBag.Currencies = new SelectList((await payroll.GetCurrenciesAsync(ct)).Select(c => new { c.CurrencyId, Name = $"{c.CurrencyId} - {c.CurrencyName}" }),
            "CurrencyId", "Name", "IDR");
        if (assign)
            ViewBag.Employees = new SelectList((await employees.GetAllAsync(ct: ct, onlyEmpNumbers: await access.VisibleEmployeesAsync(includeSelf: false)))
                .Select(e => new { e.EmpNumber, Name = e.FullName }), "EmpNumber", "Name", empNumber);
    }
}
