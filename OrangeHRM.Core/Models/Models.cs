using System.ComponentModel.DataAnnotations;

namespace OrangeHRM.Core.Models;

/// <summary>
/// User yang berhasil login. <see cref="Role"/> = role yang di-assign di ohrm_user;
/// <see cref="Roles"/> = role efektif (termasuk ESS dan role dinamis seperti Supervisor).
/// </summary>
public record AuthenticatedUser(int UserId, string UserName, string Role, int? EmpNumber, string DisplayName, IReadOnlyList<string> Roles)
{
    public bool IsAdmin => Roles.Contains("Admin", StringComparer.OrdinalIgnoreCase);
}

public class LeaveApplyModel : IValidatableObject
{
    [Required, Display(Name = "Leave Type")]
    public long? LeaveTypeId { get; set; }

    [Required, DataType(DataType.Date), Display(Name = "From Date")]
    public DateTime? FromDate { get; set; }

    [Required, DataType(DataType.Date), Display(Name = "To Date")]
    public DateTime? ToDate { get; set; }

    [StringLength(255)]
    public string? Comment { get; set; }

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (FromDate.HasValue && ToDate.HasValue && ToDate.Value.Date < FromDate.Value.Date)
            yield return new ValidationResult("To Date harus sama atau setelah From Date.", new[] { nameof(ToDate) });
        if (FromDate.HasValue && ToDate.HasValue && (ToDate.Value - FromDate.Value).TotalDays > 366)
            yield return new ValidationResult("Rentang cuti maksimal 1 tahun.", new[] { nameof(ToDate) });
    }
}

/// <summary>Ringkasan satu pengajuan cuti untuk tampilan daftar.</summary>
public record LeaveRequestSummary(
    long Id,
    int EmpNumber,
    string EmployeeName,
    string LeaveTypeName,
    DateTime DateApplied,
    DateTime? FromDate,
    DateTime? ToDate,
    decimal TotalDays,
    string Status,
    bool CanCancel,
    bool CanApprove,
    string? Comment);

public record AttendanceSummary(
    long Id,
    int EmpNumber,
    string EmployeeName,
    DateTime? PunchInUserTime,
    string? PunchInNote,
    DateTime? PunchOutUserTime,
    string? PunchOutNote,
    string State,
    double? DurationHours);

public record DashboardStats(
    int TotalEmployees,
    int OnLeaveToday,
    int PunchedInToday,
    int OpenVacancies,
    IReadOnlyList<AttendanceSummary> RecentAttendance,
    IReadOnlyList<LeaveRequestSummary> PendingLeaves);

public class SalaryInput
{
    public int Id { get; set; }

    [Required]
    public int EmpNumber { get; set; }

    [Required, StringLength(100), Display(Name = "Salary Component")]
    public string SalaryComponent { get; set; } = string.Empty;

    [Display(Name = "Pay Frequency")]
    public string? PayPeriodCode { get; set; }

    [Required, Display(Name = "Currency")]
    public string CurrencyId { get; set; } = string.Empty;

    [Required, Range(0d, 999_999_999_999d), Display(Name = "Amount")]
    public decimal? Amount { get; set; }

    [StringLength(255)]
    public string? Comments { get; set; }
}

public class PerformanceReviewInput
{
    [Required, Display(Name = "Employee")]
    public int? EmpNumber { get; set; }

    [Required, DataType(DataType.Date), Display(Name = "Review Period Start")]
    public DateTime? WorkPeriodStart { get; set; }

    [Required, DataType(DataType.Date), Display(Name = "Review Period End")]
    public DateTime? WorkPeriodEnd { get; set; }

    [Required, DataType(DataType.Date), Display(Name = "Due Date")]
    public DateTime? DueDate { get; set; }

    /// <summary>Supervisor yang menjadi reviewer (harus atasan employee di Report-to).</summary>
    [Required, Display(Name = "Supervisor Reviewer")]
    public int? SupervisorEmpNumber { get; set; }
}

public record LeaveDayInfo(int LeaveId, DateTime? Date, decimal LengthDays, short? Status, string StatusName, IReadOnlyList<string> Comments)
{
    public bool IsPending => Status == OrangeHRM.Entities.LeaveStatusCode.PendingApproval;
    public bool IsCancellable => Status == OrangeHRM.Entities.LeaveStatusCode.PendingApproval
                                 || (Status == OrangeHRM.Entities.LeaveStatusCode.Scheduled && Date >= DateTime.Today);
}

public record LeaveRequestDetail(LeaveRequestSummary Summary, IReadOnlyList<LeaveDayInfo> Days, IReadOnlyList<string> RequestComments);
