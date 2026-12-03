using Microsoft.EntityFrameworkCore;
using OrangeHRM.Data;
using OrangeHRM.Entities;

namespace OrangeHRM.Core.Services;

public record ClaimTypeItem(int Id, string Name, string? Description, bool Active);

public class ClaimSearch
{
    public string? ReferenceId { get; set; }
    public int? EventId { get; set; }
    public string? Status { get; set; }
    public DateTime? From { get; set; }
    public DateTime? To { get; set; }
    public int? EmpNumber { get; set; }
    public bool IncludePast { get; set; }
}

public record ClaimListItem(int Id, string ReferenceId, int EmpNumber, string EmployeeName, string? EventName, string? Description,
    string CurrencyId, string? Status, DateTime? CreatedDate, DateTime? SubmittedDate, decimal Amount);

public record ExpenseItem(int Id, int? ExpenseTypeId, string? ExpenseType, DateTime? Date, decimal Amount, string? Note);
public record ClaimAttachmentInfo(long Id, string? FileName, string? FileType, int? Size, string? Description, string? AttachedBy, DateTime? AttachedTime);

public record ClaimDetail(ClaimRequest Request, string EmployeeName, string? EventName, string? CurrencyName,
    IReadOnlyList<ExpenseItem> Expenses, IReadOnlyList<ClaimAttachmentInfo> Attachments)
{
    public decimal Total => Expenses.Sum(e => e.Amount);
}

public record ExpenseInput(int ExpenseTypeId, DateTime? Date, decimal Amount, string? Note);

/// <summary>Role workflow claim (kolom role pada ohrm_workflow_state_machine workflow 7).</summary>
public static class ClaimRole
{
    public const string Ess = "ESS USER", Supervisor = "SUPERVISOR", Admin = "ADMIN";
}

public interface IClaimService
{
    // ---- Configuration: events & expense types ----
    Task<List<ClaimTypeItem>> GetEventsAsync(bool activeOnly = false, CancellationToken ct = default);
    Task<ClaimEvent> SaveEventAsync(int id, string name, string? description, bool active, int? userId, CancellationToken ct = default);
    Task<int> DeleteEventsAsync(IReadOnlyCollection<int> ids, CancellationToken ct = default);
    Task<List<ClaimTypeItem>> GetExpenseTypesAsync(bool activeOnly = false, CancellationToken ct = default);
    Task<ExpenseType> SaveExpenseTypeAsync(int id, string name, string? description, bool active, int? userId, CancellationToken ct = default);
    Task<int> DeleteExpenseTypesAsync(IReadOnlyCollection<int> ids, CancellationToken ct = default);

    // ---- Claim request ----
    Task<ClaimRequest> CreateClaimAsync(int empNumber, int eventId, string currencyId, string? description, int? userId, CancellationToken ct = default);
    /// <param name="scope">null = semua employee.</param>
    Task<List<ClaimListItem>> SearchClaimsAsync(ClaimSearch search, IReadOnlyCollection<int>? scope, CancellationToken ct = default);
    Task<ClaimDetail?> GetClaimAsync(int id, CancellationToken ct = default);
    Task<int?> GetOwnerAsync(int id, CancellationToken ct = default);

    Task<ClaimExpense> SaveExpenseAsync(int requestId, int expenseId, ExpenseInput input, CancellationToken ct = default);
    Task DeleteExpensesAsync(int requestId, IReadOnlyCollection<int> expenseIds, CancellationToken ct = default);
    Task<ClaimAttachment> AddAttachmentAsync(int requestId, UploadedFile file, string? description, int? empNumber, CancellationToken ct = default);
    Task DeleteAttachmentAsync(int requestId, long attachId, CancellationToken ct = default);
    Task<ClaimAttachment?> GetAttachmentAsync(int requestId, long attachId, CancellationToken ct = default);

    // ---- Workflow ----
    /// <param name="roles">Urut prioritas, mis. [ESS USER, ADMIN] untuk claim milik sendiri.</param>
    Task<List<int>> GetAllowedActionsAsync(int requestId, IReadOnlyList<string> roles, CancellationToken ct = default);
    Task<string> PerformActionAsync(int requestId, int action, IReadOnlyList<string> roles, CancellationToken ct = default);
}

public class ClaimService(OrangeHRMContext db) : IClaimService
{
    public const int MaxAttachmentBytes = 1024 * 1024;

    // ================================================================== Events & expense types

    public async Task<List<ClaimTypeItem>> GetEventsAsync(bool activeOnly = false, CancellationToken ct = default) =>
        await db.ClaimEvents.AsNoTracking().Where(e => !e.IsDeleted && (!activeOnly || e.Status == true)).OrderBy(e => e.Name)
            .Select(e => new ClaimTypeItem(e.Id, e.Name, e.Description, e.Status == true)).ToListAsync(ct);

    public async Task<ClaimEvent> SaveEventAsync(int id, string name, string? description, bool active, int? userId, CancellationToken ct = default)
    {
        name = Req(name, "Event name", 100);
        if (await db.ClaimEvents.AnyAsync(e => !e.IsDeleted && e.Name == name && e.Id != id, ct)) throw new BusinessRuleException($"Event '{name}' sudah ada.");
        var e = id == 0 ? db.ClaimEvents.Add(new ClaimEvent { AddedBy = userId }).Entity
            : await db.ClaimEvents.FirstOrDefaultAsync(x => x.Id == id && !x.IsDeleted, ct) ?? throw new BusinessRuleException("Event tidak ditemukan.");
        e.Name = name;
        e.Description = Clean(description);
        e.Status = active;
        await db.SaveChangesAsync(ct);
        return e;
    }

    public async Task<int> DeleteEventsAsync(IReadOnlyCollection<int> ids, CancellationToken ct = default)
    {
        var list = await db.ClaimEvents.Where(e => ids.Contains(e.Id) && !e.IsDeleted).ToListAsync(ct);
        foreach (var e in list) e.IsDeleted = true;
        await db.SaveChangesAsync(ct);
        return list.Count;
    }

    public async Task<List<ClaimTypeItem>> GetExpenseTypesAsync(bool activeOnly = false, CancellationToken ct = default) =>
        await db.ExpenseTypes.AsNoTracking().Where(e => !e.IsDeleted && (!activeOnly || e.Status == true)).OrderBy(e => e.Name)
            .Select(e => new ClaimTypeItem(e.Id, e.Name, e.Description, e.Status == true)).ToListAsync(ct);

    public async Task<ExpenseType> SaveExpenseTypeAsync(int id, string name, string? description, bool active, int? userId, CancellationToken ct = default)
    {
        name = Req(name, "Expense type name", 100);
        if (description?.Length > 1000) throw new BusinessRuleException("Description maksimal 1000 karakter.");
        if (await db.ExpenseTypes.AnyAsync(e => !e.IsDeleted && e.Name == name && e.Id != id, ct)) throw new BusinessRuleException($"Expense type '{name}' sudah ada.");
        var e = id == 0 ? db.ExpenseTypes.Add(new ExpenseType { AddedBy = userId }).Entity
            : await db.ExpenseTypes.FirstOrDefaultAsync(x => x.Id == id && !x.IsDeleted, ct) ?? throw new BusinessRuleException("Expense type tidak ditemukan.");
        e.Name = name;
        e.Description = Clean(description);
        e.Status = active;
        await db.SaveChangesAsync(ct);
        return e;
    }

    public async Task<int> DeleteExpenseTypesAsync(IReadOnlyCollection<int> ids, CancellationToken ct = default)
    {
        var list = await db.ExpenseTypes.Where(e => ids.Contains(e.Id) && !e.IsDeleted).ToListAsync(ct);
        foreach (var e in list) e.IsDeleted = true;
        await db.SaveChangesAsync(ct);
        return list.Count;
    }

    // ================================================================== Claim request

    public async Task<ClaimRequest> CreateClaimAsync(int empNumber, int eventId, string currencyId, string? description, int? userId, CancellationToken ct = default)
    {
        if (!await db.Employees.AnyAsync(e => e.EmpNumber == empNumber && e.PurgedAt == null && e.TerminationId == null, ct))
            throw new BusinessRuleException("Employee tidak valid atau sudah tidak aktif.");
        if (!await db.ClaimEvents.AnyAsync(e => e.Id == eventId && !e.IsDeleted && e.Status == true, ct))
            throw new BusinessRuleException("Event tidak valid atau tidak aktif.");
        if (!await db.CurrencyTypes.AnyAsync(c => c.CurrencyId == currencyId, ct)) throw new BusinessRuleException("Currency tidak valid.");
        if (description?.Length > 1000) throw new BusinessRuleException("Remarks maksimal 1000 karakter.");

        var now = DateTime.Now;
        var next = (await db.ClaimRequests.MaxAsync(r => (int?)r.Id, ct) ?? 0) + 1;
        var request = new ClaimRequest
        {
            EmpNumber = empNumber, AddedBy = userId, EventId = eventId, CurrencyId = currencyId, Description = Clean(description),
            Status = ClaimStatus.Initiated, CreatedDate = now, ReferenceId = now.ToString("yyyyMMdd") + next.ToString("D7"),
        };
        db.ClaimRequests.Add(request);
        await db.SaveChangesAsync(ct);
        return request;
    }

    public async Task<List<ClaimListItem>> SearchClaimsAsync(ClaimSearch s, IReadOnlyCollection<int>? scope, CancellationToken ct = default)
    {
        var q = db.ClaimRequests.AsNoTracking().Where(r => r.IsDeleted == 0 && r.EmpNumber != null);
        if (scope is not null) q = q.Where(r => scope.Contains(r.EmpNumber!.Value));
        if (s.EmpNumber is int emp) q = q.Where(r => r.EmpNumber == emp);
        if (!string.IsNullOrWhiteSpace(s.ReferenceId)) q = q.Where(r => r.ReferenceId.Contains(s.ReferenceId.Trim()));
        if (s.EventId is int ev) q = q.Where(r => r.EventId == ev);
        if (!string.IsNullOrWhiteSpace(s.Status)) q = q.Where(r => r.Status == s.Status);
        if (s.From is DateTime from) q = q.Where(r => r.SubmittedDate >= from.Date || (r.SubmittedDate == null && r.CreatedDate >= from.Date));
        if (s.To is DateTime to) { var end = to.Date.AddDays(1); q = q.Where(r => (r.SubmittedDate ?? r.CreatedDate) < end); }
        if (!s.IncludePast) q = q.Where(r => db.Employees.Any(e => e.EmpNumber == r.EmpNumber && e.TerminationId == null));

        var rows = await q.OrderByDescending(r => r.Id).Take(1000).ToListAsync(ct);
        var ids = rows.Select(r => (int?)r.Id).ToList();
        var totals = await db.ClaimExpenses.AsNoTracking().Where(x => !x.IsDeleted && ids.Contains(x.RequestId))
            .GroupBy(x => x.RequestId!.Value).Select(g => new { g.Key, Sum = g.Sum(x => x.Amount ?? 0) }).ToDictionaryAsync(x => x.Key, x => x.Sum, ct);
        var empIds = rows.Select(r => r.EmpNumber!.Value).Distinct().ToList();
        var names = await db.Employees.AsNoTracking().Where(e => empIds.Contains(e.EmpNumber))
            .ToDictionaryAsync(e => e.EmpNumber, e => e.FirstName + " " + e.LastName + (e.TerminationId != null ? " (Past Employee)" : ""), ct);
        var events = await db.ClaimEvents.AsNoTracking().ToDictionaryAsync(e => e.Id, e => e.Name, ct);

        return rows.Select(r => new ClaimListItem(r.Id, r.ReferenceId, r.EmpNumber!.Value, names.GetValueOrDefault(r.EmpNumber.Value) ?? $"#{r.EmpNumber}",
            r.EventId is int e ? events.GetValueOrDefault(e) : null, r.Description, r.CurrencyId, r.Status, r.CreatedDate, r.SubmittedDate,
            totals.GetValueOrDefault(r.Id))).ToList();
    }

    public async Task<ClaimDetail?> GetClaimAsync(int id, CancellationToken ct = default)
    {
        var r = await db.ClaimRequests.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id && x.IsDeleted == 0, ct);
        if (r is null) return null;
        var emp = await db.Employees.AsNoTracking().Where(e => e.EmpNumber == r.EmpNumber).Select(e => e.FirstName + " " + e.LastName).FirstOrDefaultAsync(ct);
        var ev = await db.ClaimEvents.AsNoTracking().Where(e => e.Id == r.EventId).Select(e => e.Name).FirstOrDefaultAsync(ct);
        var cur = await db.CurrencyTypes.AsNoTracking().Where(c => c.CurrencyId == r.CurrencyId).Select(c => c.CurrencyName).FirstOrDefaultAsync(ct);
        var types = await db.ExpenseTypes.AsNoTracking().ToDictionaryAsync(t => t.Id, t => t.Name, ct);
        var expenses = await db.ClaimExpenses.AsNoTracking().Where(x => x.RequestId == id && !x.IsDeleted).OrderBy(x => x.Date).ThenBy(x => x.Id).ToListAsync(ct);
        var atts = await db.ClaimAttachments.AsNoTracking().Where(a => a.RequestId == id).OrderBy(a => a.AttachId)
            .Select(a => new { a.AttachId, a.FileName, a.FileType, a.Size, a.Description, a.AttachedBy, a.AttachedTime }).ToListAsync(ct);
        var byIds = atts.Where(a => a.AttachedBy != null).Select(a => a.AttachedBy!.Value).Distinct().ToList();
        var by = await db.Employees.AsNoTracking().Where(e => byIds.Contains(e.EmpNumber)).ToDictionaryAsync(e => e.EmpNumber, e => e.FirstName + " " + e.LastName, ct);

        return new ClaimDetail(r, emp ?? $"#{r.EmpNumber}", ev, cur,
            expenses.Select(x => new ExpenseItem(x.Id, x.ExpenseTypeId, x.ExpenseTypeId is int t ? types.GetValueOrDefault(t) : null, x.Date, x.Amount ?? 0, x.Note)).ToList(),
            atts.Select(a => new ClaimAttachmentInfo(a.AttachId, a.FileName, a.FileType, a.Size, a.Description,
                a.AttachedBy is int b ? by.GetValueOrDefault(b) : null, a.AttachedTime)).ToList());
    }

    public Task<int?> GetOwnerAsync(int id, CancellationToken ct = default) =>
        db.ClaimRequests.Where(r => r.Id == id && r.IsDeleted == 0).Select(r => r.EmpNumber).FirstOrDefaultAsync(ct);

    public async Task<ClaimExpense> SaveExpenseAsync(int requestId, int expenseId, ExpenseInput input, CancellationToken ct = default)
    {
        if (!await db.ExpenseTypes.AnyAsync(t => t.Id == input.ExpenseTypeId && !t.IsDeleted && t.Status == true, ct))
            throw new BusinessRuleException("Expense type tidak valid atau tidak aktif.");
        if (input.Date is null) throw new BusinessRuleException("Tanggal expense wajib diisi.");
        if (input.Amount <= 0 || input.Amount > 9_999_999_999.99m) throw new BusinessRuleException("Amount harus lebih dari 0 dan maksimal 9.999.999.999,99.");
        if (input.Note?.Length > 1000) throw new BusinessRuleException("Note maksimal 1000 karakter.");
        await EnsureEditableAsync(requestId, ct);

        var x = expenseId == 0
            ? db.ClaimExpenses.Add(new ClaimExpense { RequestId = requestId }).Entity
            : await db.ClaimExpenses.FirstOrDefaultAsync(e => e.Id == expenseId && e.RequestId == requestId && !e.IsDeleted, ct)
              ?? throw new BusinessRuleException("Expense tidak ditemukan.");
        x.ExpenseTypeId = input.ExpenseTypeId;
        x.Date = input.Date.Value.Date;
        x.Amount = Math.Round(input.Amount, 2);
        x.Note = Clean(input.Note);
        await db.SaveChangesAsync(ct);
        return x;
    }

    public async Task DeleteExpensesAsync(int requestId, IReadOnlyCollection<int> expenseIds, CancellationToken ct = default)
    {
        await EnsureEditableAsync(requestId, ct);
        foreach (var x in await db.ClaimExpenses.Where(e => e.RequestId == requestId && expenseIds.Contains(e.Id)).ToListAsync(ct))
            x.IsDeleted = true;
        await db.SaveChangesAsync(ct);
    }

    public async Task<ClaimAttachment> AddAttachmentAsync(int requestId, UploadedFile file, string? description, int? empNumber, CancellationToken ct = default)
    {
        if (file.Content.Length == 0) throw new BusinessRuleException("File kosong.");
        if (file.Content.Length > MaxAttachmentBytes) throw new BusinessRuleException("Ukuran lampiran maksimal 1 MB.");
        if (description?.Length > 200) throw new BusinessRuleException("Deskripsi lampiran maksimal 200 karakter.");
        await EnsureEditableAsync(requestId, ct);
        var next = (await db.ClaimAttachments.Where(a => a.RequestId == requestId).MaxAsync(a => (long?)a.AttachId, ct) ?? 0) + 1;
        var a = new ClaimAttachment
        {
            RequestId = requestId, AttachId = next, FileName = Path.GetFileName(file.FileName), FileType = file.ContentType, Size = file.Content.Length,
            Content = file.Content, Description = Clean(description), AttachedBy = empNumber, AttachedTime = DateTime.Now,
        };
        db.ClaimAttachments.Add(a);
        await db.SaveChangesAsync(ct);
        return a;
    }

    public async Task DeleteAttachmentAsync(int requestId, long attachId, CancellationToken ct = default)
    {
        await EnsureEditableAsync(requestId, ct);
        var a = await db.ClaimAttachments.FirstOrDefaultAsync(x => x.RequestId == requestId && x.AttachId == attachId, ct)
                ?? throw new BusinessRuleException("Lampiran tidak ditemukan.");
        db.ClaimAttachments.Remove(a);
        await db.SaveChangesAsync(ct);
    }

    public Task<ClaimAttachment?> GetAttachmentAsync(int requestId, long attachId, CancellationToken ct = default) =>
        db.ClaimAttachments.AsNoTracking().FirstOrDefaultAsync(x => x.RequestId == requestId && x.AttachId == attachId, ct);

    /// <summary>Expense &amp; lampiran hanya bisa diubah selama claim belum diproses (INITIATED atau REJECTED).</summary>
    private async Task EnsureEditableAsync(int requestId, CancellationToken ct)
    {
        var status = await db.ClaimRequests.Where(r => r.Id == requestId && r.IsDeleted == 0).Select(r => r.Status).FirstOrDefaultAsync(ct)
                     ?? throw new BusinessRuleException("Claim tidak ditemukan.");
        if (status is not (ClaimStatus.Initiated or ClaimStatus.Rejected))
            throw new BusinessRuleException($"Claim berstatus {status} tidak bisa diubah.");
    }

    // ================================================================== Workflow

    private async Task<List<WorkflowStateMachine>> RulesAsync(string? status, IReadOnlyList<string> roles, CancellationToken ct) =>
        await db.WorkflowStateMachines.AsNoTracking()
            .Where(w => w.Workflow == WorkflowStateMachine.FlowClaim && w.State == status && roles.Contains(w.Role)).ToListAsync(ct);

    public async Task<List<int>> GetAllowedActionsAsync(int requestId, IReadOnlyList<string> roles, CancellationToken ct = default)
    {
        var status = await db.ClaimRequests.Where(r => r.Id == requestId && r.IsDeleted == 0).Select(r => r.Status).FirstOrDefaultAsync(ct);
        if (status is null || roles.Count == 0) return new();
        return (await RulesAsync(status, roles, ct)).Select(w => int.TryParse(w.Action, out var n) ? n : 0).Where(n => n > 0).Distinct().OrderBy(n => n).ToList();
    }

    public async Task<string> PerformActionAsync(int requestId, int action, IReadOnlyList<string> roles, CancellationToken ct = default)
    {
        var r = await db.ClaimRequests.FirstOrDefaultAsync(x => x.Id == requestId && x.IsDeleted == 0, ct) ?? throw new BusinessRuleException("Claim tidak ditemukan.");
        var rules = await RulesAsync(r.Status, roles, ct);
        // role pertama (prioritas) yang punya aksi ini menentukan status hasil
        var rule = roles.Select(role => rules.FirstOrDefault(w => w.Role == role && w.Action == action.ToString())).FirstOrDefault(w => w is not null)
                   ?? throw new BusinessRuleException($"Aksi {ClaimAction.Label(action)} tidak diizinkan untuk claim berstatus {r.Status}.");
        if (action == ClaimAction.Submit && !await db.ClaimExpenses.AnyAsync(x => x.RequestId == requestId && !x.IsDeleted, ct))
            throw new BusinessRuleException("Tambahkan minimal satu expense sebelum submit.");

        r.Status = rule.ResultingState;
        if (action == ClaimAction.Submit) r.SubmittedDate = DateTime.Now;
        await db.SaveChangesAsync(ct);
        return r.Status;
    }

    private static string Req(string? v, string label, int max)
    {
        var s = (v ?? "").Trim();
        if (s.Length == 0) throw new BusinessRuleException($"{label} wajib diisi.");
        if (s.Length > max) throw new BusinessRuleException($"{label} maksimal {max} karakter.");
        return s;
    }

    private static string? Clean(string? s) => string.IsNullOrWhiteSpace(s) ? null : s.Trim();
}
