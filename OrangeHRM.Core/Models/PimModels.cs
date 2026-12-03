using System.ComponentModel.DataAnnotations;

namespace OrangeHRM.Core.Models;

public class ContactInput
{
    [StringLength(100), Display(Name = "Street 1")] public string? Street1 { get; set; }
    [StringLength(100), Display(Name = "Street 2")] public string? Street2 { get; set; }
    [StringLength(100)] public string? City { get; set; }
    [StringLength(100), Display(Name = "State/Province")] public string? Province { get; set; }
    [StringLength(20), Display(Name = "Zip/Postal Code")] public string? ZipCode { get; set; }
    [StringLength(100), Display(Name = "Country")] public string? CountryCode { get; set; }
    [StringLength(50), Display(Name = "Home")] public string? HomeTelephone { get; set; }
    [StringLength(50)] public string? Mobile { get; set; }
    [StringLength(50), Display(Name = "Work")] public string? WorkTelephone { get; set; }
    [StringLength(50), EmailAddress, Display(Name = "Work Email")] public string? WorkEmail { get; set; }
    [StringLength(50), EmailAddress, Display(Name = "Other Email")] public string? OtherEmail { get; set; }
}

public class JobInput
{
    [DataType(DataType.Date), Display(Name = "Joined Date")] public DateTime? JoinedDate { get; set; }
    [Display(Name = "Job Title")] public int? JobTitleId { get; set; }
    [Display(Name = "Job Category")] public int? JobCategoryId { get; set; }
    [Display(Name = "Sub Unit")] public int? SubunitId { get; set; }
    [Display(Name = "Location")] public int? LocationId { get; set; }
    [Display(Name = "Employment Status")] public int? EmploymentStatusId { get; set; }
    [DataType(DataType.Date), Display(Name = "Contract Start Date")] public DateTime? ContractStart { get; set; }
    [DataType(DataType.Date), Display(Name = "Contract End Date")] public DateTime? ContractEnd { get; set; }
}

public class TerminationInput
{
    [Required, Display(Name = "Reason")] public int? ReasonId { get; set; }
    [Required, DataType(DataType.Date), Display(Name = "Date")] public DateTime? Date { get; set; }
    [StringLength(255)] public string? Note { get; set; }
}

public record ReportToItem(int EmpNumber, string Name, int MethodId, string Method);

public record ReportToInfo(IReadOnlyList<ReportToItem> Supervisors, IReadOnlyList<ReportToItem> Subordinates);

public record JobInfo(JobInput Job, OrangeHRM.Entities.EmpTermination? Termination);
