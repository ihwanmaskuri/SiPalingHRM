using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace OrangeHRM.Entities;

[Table("ohrm_leave_type")]
public class LeaveType
{
    [Key, Column("id")]
    public long Id { get; set; }

    [Required, Column("name"), StringLength(50)]
    public string Name { get; set; } = string.Empty;

    [Column("deleted")]
    public bool Deleted { get; set; }

    [Column("exclude_in_reports_if_no_entitlement")]
    public bool ExcludeInReportsIfNoEntitlement { get; set; }

    [Column("operational_country_id")]
    public long? OperationalCountryId { get; set; }
}

/// <summary>Header pengajuan cuti; detail per hari ada di <see cref="Leave"/>.</summary>
[Table("ohrm_leave_request")]
public class LeaveRequest
{
    [Key, Column("id")]
    public long Id { get; set; }

    [Column("leave_type_id")]
    public long LeaveTypeId { get; set; }

    [Column("date_applied", TypeName = "date")]
    public DateTime DateApplied { get; set; }

    [Column("emp_number")]
    public int EmpNumber { get; set; }

    public LeaveType? LeaveType { get; set; }
    public Employee? Employee { get; set; }
    public List<Leave> Leaves { get; set; } = new();
    public List<LeaveRequestComment> Comments { get; set; } = new();
}

/// <summary>Satu baris per hari cuti.</summary>
[Table("ohrm_leave")]
public class Leave
{
    [Key, Column("id")]
    public int Id { get; set; }

    [Column("date", TypeName = "date")]
    public DateTime? Date { get; set; }

    [Column("length_hours", TypeName = "decimal(6,2)")]
    public decimal? LengthHours { get; set; }

    [Column("length_days", TypeName = "decimal(6,4)")]
    public decimal? LengthDays { get; set; }

    /// <summary>Lihat <see cref="LeaveStatusCode"/>.</summary>
    [Column("status")]
    public short? Status { get; set; }

    [Column("leave_request_id")]
    public long LeaveRequestId { get; set; }

    [Column("leave_type_id")]
    public long LeaveTypeId { get; set; }

    [Column("emp_number")]
    public int EmpNumber { get; set; }

    [Column("start_time")]
    public TimeSpan? StartTime { get; set; }

    [Column("end_time")]
    public TimeSpan? EndTime { get; set; }

    /// <summary>0 = full day, 1 = half day morning, 2 = half day afternoon, 3 = specify time.</summary>
    [Column("duration_type")]
    public short DurationType { get; set; }

    public LeaveRequest? LeaveRequest { get; set; }
}

[Table("ohrm_leave_request_comment")]
public class LeaveRequestComment
{
    [Key, Column("id")]
    public int Id { get; set; }

    [Column("leave_request_id")]
    public long LeaveRequestId { get; set; }

    [Column("created")]
    public DateTime? Created { get; set; }

    [Column("created_by_id")]
    public int? CreatedById { get; set; }

    [Column("created_by_emp_number")]
    public int? CreatedByEmpNumber { get; set; }

    [Column("comments"), StringLength(255)]
    public string? Comments { get; set; }
}

[Table("ohrm_leave_status")]
public class LeaveStatus
{
    [Key, Column("id")]
    public int Id { get; set; }

    [Column("status")]
    public short Status { get; set; }

    [Column("name"), StringLength(100)]
    public string Name { get; set; } = string.Empty;
}

/// <summary>Nilai kolom ohrm_leave.status (sesuai tabel ohrm_leave_status).</summary>
public static class LeaveStatusCode
{
    public const short Rejected = -1;
    public const short Cancelled = 0;
    public const short PendingApproval = 1;
    public const short Scheduled = 2;
    public const short Taken = 3;
    public const short Weekend = 4;
    public const short Holiday = 5;

    public static string Name(short? status) => status switch
    {
        Rejected => "Rejected",
        Cancelled => "Cancelled",
        PendingApproval => "Pending Approval",
        Scheduled => "Scheduled",
        Taken => "Taken",
        Weekend => "Weekend",
        Holiday => "Holiday",
        _ => "-"
    };
}
