using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace OrangeHRM.Entities;

/// <summary>Tabel hs_hr_employee (PIM). Hanya kolom yang dipakai aplikasi yang dipetakan.</summary>
[Table("hs_hr_employee")]
public class Employee
{
    [Key, Column("emp_number")]
    [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
    public int EmpNumber { get; set; }

    [Column("employee_id"), StringLength(50)]
    [Display(Name = "Employee Id")]
    public string? EmployeeId { get; set; }

    [Required, Column("emp_firstname"), StringLength(100)]
    [Display(Name = "First Name")]
    public string FirstName { get; set; } = string.Empty;

    [Column("emp_middle_name"), StringLength(100)]
    [Display(Name = "Middle Name")]
    public string MiddleName { get; set; } = string.Empty;   // NOT NULL di DB

    [Required, Column("emp_lastname"), StringLength(100)]
    [Display(Name = "Last Name")]
    public string LastName { get; set; } = string.Empty;

    [Column("emp_birthday", TypeName = "date"), DataType(DataType.Date)]
    [Display(Name = "Date of Birth")]
    public DateTime? Birthday { get; set; }

    /// <summary>1 = Male, 2 = Female (konvensi OrangeHRM).</summary>
    [Column("emp_gender")]
    public short? Gender { get; set; }

    [Column("emp_marital_status"), StringLength(20)]
    [Display(Name = "Marital Status")]
    public string? MaritalStatus { get; set; }

    [Column("job_title_code")]
    [Display(Name = "Job Title")]
    public int? JobTitleId { get; set; }

    [Column("emp_status")]
    public int? EmploymentStatusId { get; set; }

    [Column("work_station")]
    [Display(Name = "Sub Unit")]
    public int? SubunitId { get; set; }

    [Column("emp_mobile"), StringLength(50)]
    public string? Mobile { get; set; }

    [Column("emp_work_telephone"), StringLength(50)]
    [Display(Name = "Work Telephone")]
    public string? WorkTelephone { get; set; }

    [Column("emp_work_email"), StringLength(50), EmailAddress]
    [Display(Name = "Work Email")]
    public string? WorkEmail { get; set; }

    [Column("emp_oth_email"), StringLength(50), EmailAddress]
    [Display(Name = "Other Email")]
    public string? OtherEmail { get; set; }

    [Column("joined_date", TypeName = "date"), DataType(DataType.Date)]
    [Display(Name = "Joined Date")]
    public DateTime? JoinedDate { get; set; }

    [Column("termination_id")]
    public int? TerminationId { get; set; }

    [Column("purged_at")]
    public DateTime? PurgedAt { get; set; }

    public JobTitle? JobTitle { get; set; }
    public Subunit? Subunit { get; set; }

    [NotMapped]
    public string FullName => string.Join(' ', new[] { FirstName, MiddleName, LastName }.Where(s => !string.IsNullOrWhiteSpace(s)));

    [NotMapped]
    public bool IsActive => TerminationId == null && PurgedAt == null;
}
