using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace OrangeHRM.Entities;

[Table("ohrm_customer")]
public class Customer
{
    [Key, Column("customer_id")] public int Id { get; set; }
    [Required, Column("name"), StringLength(100)] public string Name { get; set; } = string.Empty;
    [Column("description"), StringLength(255)] public string? Description { get; set; }
    [Column("is_deleted")] public bool? IsDeleted { get; set; }
}

[Table("ohrm_project")]
public class Project
{
    [Key, Column("project_id")] public int Id { get; set; }
    [Column("customer_id")] public int CustomerId { get; set; }
    [Column("name"), StringLength(100)] public string? Name { get; set; }
    [Column("description"), StringLength(256)] public string? Description { get; set; }
    [Column("is_deleted")] public bool? IsDeleted { get; set; }

    public Customer? Customer { get; set; }
    public List<ProjectActivity> Activities { get; set; } = new();
    public List<ProjectAdmin> Admins { get; set; } = new();
}

[Table("ohrm_project_activity")]
public class ProjectActivity
{
    [Key, Column("activity_id")] public int Id { get; set; }
    [Column("project_id")] public int ProjectId { get; set; }
    [Column("name"), StringLength(110)] public string? Name { get; set; }
    [Column("is_deleted")] public bool? IsDeleted { get; set; }
}

/// <summary>Timesheet mingguan employee. state: NOT SUBMITTED, SUBMITTED, APPROVED, REJECTED.</summary>
[Table("ohrm_timesheet")]
public class Timesheet
{
    public const string NotSubmitted = "NOT SUBMITTED";
    public const string Submitted = "SUBMITTED";
    public const string Approved = "APPROVED";
    public const string Rejected = "REJECTED";

    [Key, Column("timesheet_id")] public long Id { get; set; }
    [Required, Column("state"), StringLength(255)] public string State { get; set; } = NotSubmitted;
    [Column("start_date", TypeName = "date")] public DateTime StartDate { get; set; }
    [Column("end_date", TypeName = "date")] public DateTime EndDate { get; set; }
    /// <summary>Berisi emp_number.</summary>
    [Column("employee_id")] public long EmpNumber { get; set; }

    public List<TimesheetItem> Items { get; set; } = new();
    public List<TimesheetActionLog> Actions { get; set; } = new();
}

/// <summary>Jam kerja per hari per project activity. duration dalam detik.</summary>
[Table("ohrm_timesheet_item")]
public class TimesheetItem
{
    [Key, Column("timesheet_item_id")] public long Id { get; set; }
    [Column("timesheet_id")] public long TimesheetId { get; set; }
    [Column("date", TypeName = "date")] public DateTime Date { get; set; }
    [Column("duration")] public long? Duration { get; set; }
    [Column("comment")] public string? Comment { get; set; }
    [Column("project_id")] public long ProjectId { get; set; }
    [Column("employee_id")] public long EmpNumber { get; set; }
    [Column("activity_id")] public long ActivityId { get; set; }
}

[Table("ohrm_timesheet_action_log")]
public class TimesheetActionLog
{
    [Key, Column("timesheet_action_log_id")] public long Id { get; set; }
    [Column("comment"), StringLength(255)] public string? Comment { get; set; }
    [Column("action"), StringLength(255)] public string? Action { get; set; }
    [Column("date_time", TypeName = "date")] public DateTime DateTime { get; set; }
    /// <summary>ohrm_user.id</summary>
    [Column("performed_by")] public int? PerformedBy { get; set; }
    [Column("timesheet_id")] public long TimesheetId { get; set; }
}
