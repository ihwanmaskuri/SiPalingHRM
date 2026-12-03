using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace OrangeHRM.Entities;

[Table("ohrm_module")]
public class Module
{
    [Key, Column("id")] public int Id { get; set; }
    [Column("name"), StringLength(120)] public string Name { get; set; } = string.Empty;
    [Column("status")] public short? Status { get; set; }
    [Column("display_name"), StringLength(120)] public string? DisplayName { get; set; }
}

/// <summary>Halaman/aksi OrangeHRM. action_url dipakai sebagai kunci hak akses screen.</summary>
[Table("ohrm_screen")]
public class Screen
{
    [Key, Column("id")] public int Id { get; set; }
    [Column("name"), StringLength(100)] public string Name { get; set; } = string.Empty;
    [Column("module_id")] public int ModuleId { get; set; }
    [Column("action_url"), StringLength(255)] public string ActionUrl { get; set; } = string.Empty;
    [Column("menu_configurator"), StringLength(255)] public string? MenuConfigurator { get; set; }

    public Module? Module { get; set; }
}

[Table("ohrm_user_role_screen")]
public class UserRoleScreen
{
    [Key, Column("id")] public int Id { get; set; }
    [Column("user_role_id")] public int UserRoleId { get; set; }
    [Column("screen_id")] public int ScreenId { get; set; }
    [Column("can_read")] public bool CanRead { get; set; }
    [Column("can_create")] public bool CanCreate { get; set; }
    [Column("can_update")] public bool CanUpdate { get; set; }
    [Column("can_delete")] public bool CanDelete { get; set; }

    public UserRole? UserRole { get; set; }
    public Screen? Screen { get; set; }
}

/// <summary>Kelompok data (mis. personal_information, leave_list) untuk hak akses level data.</summary>
[Table("ohrm_data_group")]
public class DataGroup
{
    [Key, Column("id")] public int Id { get; set; }
    [Column("name"), StringLength(255)] public string Name { get; set; } = string.Empty;
    [Column("description"), StringLength(255)] public string? Description { get; set; }
    [Column("can_read")] public short? CanRead { get; set; }
    [Column("can_create")] public short? CanCreate { get; set; }
    [Column("can_update")] public short? CanUpdate { get; set; }
    [Column("can_delete")] public short? CanDelete { get; set; }
}

/// <summary>Hak akses role ke data group. self = 1: berlaku untuk data milik sendiri.</summary>
[Table("ohrm_user_role_data_group")]
public class UserRoleDataGroup
{
    [Key, Column("id")] public int Id { get; set; }
    [Column("user_role_id")] public int? UserRoleId { get; set; }
    [Column("data_group_id")] public int? DataGroupId { get; set; }
    [Column("can_read")] public short? CanRead { get; set; }
    [Column("can_create")] public short? CanCreate { get; set; }
    [Column("can_update")] public short? CanUpdate { get; set; }
    [Column("can_delete")] public short? CanDelete { get; set; }
    [Column("self")] public short? Self { get; set; }

    public UserRole? UserRole { get; set; }
    public DataGroup? DataGroup { get; set; }
}

/// <summary>Relasi atasan-bawahan. reporting_mode: 1 = Direct, 2 = Indirect.</summary>
[Table("hs_hr_emp_reportto")]
public class EmpReportTo
{
    [Column("erep_sup_emp_number")] public int SupervisorEmpNumber { get; set; }
    [Column("erep_sub_emp_number")] public int SubordinateEmpNumber { get; set; }
    [Column("erep_reporting_mode")] public int ReportingMode { get; set; }
}

/// <summary>Role dinamis Interviewer: interviewer_id = emp_number.</summary>
[Table("ohrm_job_interview_interviewer")]
public class JobInterviewInterviewer
{
    [Column("interview_id")] public int InterviewId { get; set; }
    [Column("interviewer_id")] public int InterviewerEmpNumber { get; set; }
}

/// <summary>Role dinamis ProjectAdmin.</summary>
[Table("ohrm_project_admin")]
public class ProjectAdmin
{
    [Column("project_id")] public int ProjectId { get; set; }
    [Column("emp_number")] public int EmpNumber { get; set; }

    public Employee? Employee { get; set; }
}

/// <summary>Role dinamis Reviewer (performance tracker): reviewer_id = emp_number.</summary>
[Table("ohrm_performance_tracker_reviewer")]
public class PerformanceTrackerReviewer
{
    [Key, Column("id")] public int Id { get; set; }
    [Column("performance_track_id")] public int PerformanceTrackId { get; set; }
    [Column("reviewer_id")] public int ReviewerEmpNumber { get; set; }
    [Column("added_date")] public DateTime? AddedDate { get; set; }
    [Column("status")] public int? Status { get; set; }
}
