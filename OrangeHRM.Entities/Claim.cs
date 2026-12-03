using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace OrangeHRM.Entities;

[Table("ohrm_claim_event")]
public class ClaimEvent
{
    [Key, Column("id")] public int Id { get; set; }
    [Column("name"), StringLength(100)] public string Name { get; set; } = "";
    [Column("description")] public string? Description { get; set; }
    /// <summary>user_id pembuat.</summary>
    [Column("added_by")] public int? AddedBy { get; set; }
    /// <summary>true = Active.</summary>
    [Column("status")] public bool? Status { get; set; }
    [Column("is_deleted")] public bool IsDeleted { get; set; }
}

[Table("ohrm_expense_type")]
public class ExpenseType
{
    [Key, Column("id")] public int Id { get; set; }
    [Column("name"), StringLength(100)] public string Name { get; set; } = "";
    [Column("description"), StringLength(1000)] public string? Description { get; set; }
    [Column("added_by")] public int? AddedBy { get; set; }
    [Column("status")] public bool? Status { get; set; }
    [Column("is_deleted")] public bool IsDeleted { get; set; }
}

[Table("ohrm_claim_request")]
public class ClaimRequest
{
    [Key, Column("id")] public int Id { get; set; }
    [Column("emp_number")] public int? EmpNumber { get; set; }
    /// <summary>user_id yang membuat (ESS sendiri atau Admin/Supervisor lewat Assign Claim).</summary>
    [Column("added_by")] public int? AddedBy { get; set; }
    [Column("reference_id"), StringLength(255)] public string ReferenceId { get; set; } = "";
    [Column("event_type_id")] public int? EventId { get; set; }
    [Column("description"), StringLength(1000)] public string? Description { get; set; }
    [Column("currency_id"), StringLength(3)] public string CurrencyId { get; set; } = "";
    [Column("is_deleted")] public short IsDeleted { get; set; }
    /// <summary>Lihat <see cref="ClaimStatus"/>.</summary>
    [Column("status"), StringLength(255)] public string? Status { get; set; }
    [Column("created_date")] public DateTime? CreatedDate { get; set; }
    [Column("submitted_date")] public DateTime? SubmittedDate { get; set; }
}

[Table("ohrm_expense")]
public class ClaimExpense
{
    [Key, Column("id")] public int Id { get; set; }
    [Column("expense_type_id")] public int? ExpenseTypeId { get; set; }
    [Column("date")] public DateTime? Date { get; set; }
    [Column("amount", TypeName = "decimal(12,2)")] public decimal? Amount { get; set; }
    [Column("note"), StringLength(1000)] public string? Note { get; set; }
    [Column("request_id")] public int? RequestId { get; set; }
    [Column("is_deleted")] public bool IsDeleted { get; set; }
}

/// <summary>PK komposit (request_id, eattach_id); eattach_id = nomor urut per request.</summary>
[Table("ohrm_claim_attachment")]
public class ClaimAttachment
{
    [Column("request_id")] public int RequestId { get; set; }
    [Column("eattach_id")] public long AttachId { get; set; }
    [Column("eattach_size")] public int? Size { get; set; }
    [Column("eattach_desc"), StringLength(1000)] public string? Description { get; set; }
    [Column("eattach_filename"), StringLength(1000)] public string? FileName { get; set; }
    [Column("eattach_attachment")] public byte[]? Content { get; set; }
    [Column("eattach_type"), StringLength(200)] public string? FileType { get; set; }
    /// <summary>emp_number pengunggah.</summary>
    [Column("attached_by")] public int? AttachedBy { get; set; }
    [Column("attached_time")] public DateTime? AttachedTime { get; set; }
}

public static class ClaimStatus
{
    public const string Initiated = "INITIATED", Submitted = "SUBMITTED", Approved = "APPROVED", Rejected = "REJECTED",
        Cancelled = "CANCELLED", Paid = "PAID";
}

/// <summary>Aksi workflow 7 (ohrm_workflow_state_machine).</summary>
public static class ClaimAction
{
    public const int Submit = 1, Approve = 2, Pay = 3, Cancel = 4, Reject = 5;

    public static string Label(int a) => a switch
    {
        Submit => "Submit", Approve => "Approve", Pay => "Pay", Cancel => "Cancel", Reject => "Reject", _ => a.ToString(),
    };
}
