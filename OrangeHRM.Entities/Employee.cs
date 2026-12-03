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

    [Column("emp_nick_name"), StringLength(100), Display(Name = "Nickname")]
    public string? NickName { get; set; }

    /// <summary>1 = perokok.</summary>
    [Column("emp_smoker")]
    public short? Smoker { get; set; }

    [Column("nation_code"), Display(Name = "Nationality")]
    public int? NationalityId { get; set; }

    [Column("emp_other_id"), StringLength(100), Display(Name = "Other Id")]
    public string? OtherId { get; set; }

    [Column("emp_dri_lice_num"), StringLength(100), Display(Name = "Driver's License Number")]
    public string? DriverLicenseNumber { get; set; }

    [Column("emp_dri_lice_exp_date", TypeName = "date"), DataType(DataType.Date), Display(Name = "License Expiry Date")]
    public DateTime? DriverLicenseExpiry { get; set; }

    [Column("emp_military_service"), StringLength(100), Display(Name = "Military Service")]
    public string? MilitaryService { get; set; }

    [Column("job_title_code")]
    [Display(Name = "Job Title")]
    public int? JobTitleId { get; set; }

    [Column("emp_status"), Display(Name = "Employment Status")]
    public int? EmploymentStatusId { get; set; }

    [Column("eeo_cat_code"), Display(Name = "Job Category")]
    public int? JobCategoryId { get; set; }

    [Column("work_station")]
    [Display(Name = "Sub Unit")]
    public int? SubunitId { get; set; }

    // ---- Contact details ----
    [Column("emp_street1"), StringLength(100), Display(Name = "Street 1")] public string? Street1 { get; set; }
    [Column("emp_street2"), StringLength(100), Display(Name = "Street 2")] public string? Street2 { get; set; }
    [Column("city_code"), StringLength(100)] public string? City { get; set; }
    [Column("provin_code"), StringLength(100), Display(Name = "State/Province")] public string? Province { get; set; }
    [Column("emp_zipcode"), StringLength(20), Display(Name = "Zip/Postal Code")] public string? ZipCode { get; set; }
    [Column("coun_code"), StringLength(100), Display(Name = "Country")] public string? CountryCode { get; set; }
    [Column("emp_hm_telephone"), StringLength(50), Display(Name = "Home Telephone")] public string? HomeTelephone { get; set; }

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

    // ---- Custom fields (definisi di hs_hr_custom_fields) ----
    [Column("custom1"), StringLength(250)] public string? Custom1 { get; set; }
    [Column("custom2"), StringLength(250)] public string? Custom2 { get; set; }
    [Column("custom3"), StringLength(250)] public string? Custom3 { get; set; }
    [Column("custom4"), StringLength(250)] public string? Custom4 { get; set; }
    [Column("custom5"), StringLength(250)] public string? Custom5 { get; set; }
    [Column("custom6"), StringLength(250)] public string? Custom6 { get; set; }
    [Column("custom7"), StringLength(250)] public string? Custom7 { get; set; }
    [Column("custom8"), StringLength(250)] public string? Custom8 { get; set; }
    [Column("custom9"), StringLength(250)] public string? Custom9 { get; set; }
    [Column("custom10"), StringLength(250)] public string? Custom10 { get; set; }

    public string? GetCustom(int fieldNum) => fieldNum switch
    {
        1 => Custom1, 2 => Custom2, 3 => Custom3, 4 => Custom4, 5 => Custom5,
        6 => Custom6, 7 => Custom7, 8 => Custom8, 9 => Custom9, 10 => Custom10,
        _ => throw new ArgumentOutOfRangeException(nameof(fieldNum)),
    };

    public void SetCustom(int fieldNum, string? value)
    {
        switch (fieldNum)
        {
            case 1: Custom1 = value; break;
            case 2: Custom2 = value; break;
            case 3: Custom3 = value; break;
            case 4: Custom4 = value; break;
            case 5: Custom5 = value; break;
            case 6: Custom6 = value; break;
            case 7: Custom7 = value; break;
            case 8: Custom8 = value; break;
            case 9: Custom9 = value; break;
            case 10: Custom10 = value; break;
            default: throw new ArgumentOutOfRangeException(nameof(fieldNum));
        }
    }

    [Column("purged_at")]
    public DateTime? PurgedAt { get; set; }

    public JobTitle? JobTitle { get; set; }
    public Subunit? Subunit { get; set; }
    public EmploymentStatus? EmploymentStatus { get; set; }
    public Nationality? Nationality { get; set; }
    public EmpTermination? Termination { get; set; }

    [NotMapped]
    public string FullName => string.Join(' ', new[] { FirstName, MiddleName, LastName }.Where(s => !string.IsNullOrWhiteSpace(s)));

    [NotMapped]
    public bool IsActive => TerminationId == null && PurgedAt == null;
}
