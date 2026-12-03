using System.ComponentModel.DataAnnotations;
using OrangeHRM.Core.Models;
using OrangeHRM.Entities;

namespace OrangeHRM.Web.Models;

public class LoginViewModel
{
    [Required, Display(Name = "Username")]
    public string UserName { get; set; } = string.Empty;

    [Required, DataType(DataType.Password)]
    public string Password { get; set; } = string.Empty;

    public string? ReturnUrl { get; set; }
}

public class LeaveApplyViewModel : LeaveApplyModel
{
    /// <summary>Hanya Admin yang boleh mengajukan untuk employee lain.</summary>
    [Display(Name = "Employee")]
    public int? EmpNumber { get; set; }
}

public class AttendanceViewModel
{
    public AttendanceRecord? Latest { get; set; }
    public bool IsPunchedIn => Latest?.State == AttendanceRecord.StatePunchedIn;
    public List<AttendanceSummary> Records { get; set; } = new();
    public DateTime From { get; set; }
    public DateTime To { get; set; }
    public bool ShowAll { get; set; }

    [StringLength(255)]
    public string? Note { get; set; }
}

public class AdminIndexViewModel
{
    public List<JobTitle> JobTitles { get; set; } = new();
    public List<Subunit> Subunits { get; set; } = new();
    public List<Location> Locations { get; set; } = new();
    public List<LeaveType> LeaveTypes { get; set; } = new();
    public JobTitle NewJobTitle { get; set; } = new();
}

public class EmployeeSalaryViewModel
{
    public Employee Employee { get; set; } = null!;
    public List<EmpBasicSalary> Salaries { get; set; } = new();
    public SalaryInput Input { get; set; } = new();
    public OrangeHRM.Core.Security.CrudPermission Permission { get; set; }
}

public class RecruitmentIndexViewModel
{
    public List<JobVacancy> Vacancies { get; set; } = new();
    public List<JobCandidate> Candidates { get; set; } = new();
}

public class ChangePasswordViewModel
{
    [Required, DataType(DataType.Password), Display(Name = "Current Password")]
    public string CurrentPassword { get; set; } = string.Empty;

    [Required, DataType(DataType.Password), Display(Name = "New Password")]
    public string NewPassword { get; set; } = string.Empty;

    [Required, DataType(DataType.Password), Display(Name = "Confirm New Password")]
    [Compare(nameof(NewPassword), ErrorMessage = "Konfirmasi password tidak sama.")]
    public string ConfirmPassword { get; set; } = string.Empty;
}

public class ErrorViewModel
{
    public string? RequestId { get; set; }
}

public class QualificationsViewModel
{
    public List<WorkExperience> Work { get; set; } = new();
    public List<EmpEducation> Education { get; set; } = new();
    public List<EmpSkill> Skills { get; set; } = new();
    public List<EmpLanguage> Languages { get; set; } = new();
    public List<EmpLicense> Licenses { get; set; } = new();
    public OrangeHRM.Core.Security.CrudPermission WorkPerm { get; set; }
    public OrangeHRM.Core.Security.CrudPermission EducationPerm { get; set; }
    public OrangeHRM.Core.Security.CrudPermission SkillPerm { get; set; }
    public OrangeHRM.Core.Security.CrudPermission LanguagePerm { get; set; }
    public OrangeHRM.Core.Security.CrudPermission LicensePerm { get; set; }
}
