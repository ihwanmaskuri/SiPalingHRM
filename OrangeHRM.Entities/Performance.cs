using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace OrangeHRM.Entities;

[Table("ohrm_kpi")]
public class Kpi
{
    [Key, Column("id")]
    public long Id { get; set; }

    [Column("job_title_code")]
    public int JobTitleId { get; set; }

    [Column("kpi_indicators"), StringLength(255)]
    public string? Indicators { get; set; }

    [Column("min_rating")]
    public int? MinRating { get; set; }

    [Column("max_rating")]
    public int? MaxRating { get; set; }

    [Column("default_kpi")]
    public short? DefaultKpi { get; set; }

    [Column("deleted_at")]
    public DateTime? DeletedAt { get; set; }

    public JobTitle? JobTitle { get; set; }
}

[Table("ohrm_performance_review")]
public class PerformanceReview
{
    [Key, Column("id")]
    public int Id { get; set; }

    /// <summary>Lihat <see cref="PerformanceReviewStatus"/>.</summary>
    [Column("status_id")]
    public int? StatusId { get; set; }

    [Column("employee_number")]
    [Display(Name = "Employee")]
    public int? EmpNumber { get; set; }

    [Column("work_period_start", TypeName = "date"), DataType(DataType.Date)]
    [Display(Name = "Review Period Start")]
    public DateTime? WorkPeriodStart { get; set; }

    [Column("work_period_end", TypeName = "date"), DataType(DataType.Date)]
    [Display(Name = "Review Period End")]
    public DateTime? WorkPeriodEnd { get; set; }

    [Column("job_title_code")]
    public int? JobTitleId { get; set; }

    [Column("department_id")]
    public int? DepartmentId { get; set; }

    [Column("due_date", TypeName = "date"), DataType(DataType.Date)]
    [Display(Name = "Due Date")]
    public DateTime? DueDate { get; set; }

    [Column("completed_date", TypeName = "date")]
    public DateTime? CompletedDate { get; set; }

    [Column("activated_date")]
    public DateTime? ActivatedDate { get; set; }

    [Column("final_comment")]
    public string? FinalComment { get; set; }

    [Column("final_rate", TypeName = "decimal(18,2)")]
    public decimal? FinalRate { get; set; }

    public Employee? Employee { get; set; }
    public JobTitle? JobTitle { get; set; }
}

public static class PerformanceReviewStatus
{
    public const int Inactive = 1;
    public const int Activated = 2;
    public const int InProgress = 3;
    public const int Completed = 4;

    public static string Name(int? id) => id switch
    {
        Inactive => "Inactive",
        Activated => "Activated",
        InProgress => "In Progress",
        Completed => "Completed",
        _ => "-"
    };
}

/// <summary>Reviewer sebuah performance review: grup 1 = Supervisor, grup 2 = Employee (self review).</summary>
[Table("ohrm_reviewer")]
public class Reviewer
{
    public const int GroupSupervisor = 1, GroupEmployee = 2;
    public const int StatusActivated = 1, StatusInProgress = 2, StatusCompleted = 3;

    [Key, Column("id")] public int Id { get; set; }
    [Column("review_id")] public int? ReviewId { get; set; }
    [Column("employee_number")] public int? EmpNumber { get; set; }
    [Column("status")] public int? Status { get; set; }
    [Column("reviewer_group_id")] public int? GroupId { get; set; }
    [Column("completed_date")] public DateTime? CompletedDate { get; set; }
    [Column("comment")] public string? Comment { get; set; }
}

[Table("ohrm_reviewer_rating")]
public class ReviewerRating
{
    [Key, Column("id")] public int Id { get; set; }
    [Column("rating", TypeName = "decimal(18,2)")] public decimal? Rating { get; set; }
    [Column("kpi_id")] public int? KpiId { get; set; }
    [Column("review_id")] public int? ReviewId { get; set; }
    [Column("reviewer_id")] public int ReviewerId { get; set; }
    [Column("comment")] public string? Comment { get; set; }
}

[Table("ohrm_performance_track")]
public class PerformanceTracker
{
    public const int StatusActive = 1, StatusDeleted = 2;

    [Key, Column("id")] public int Id { get; set; }
    [Column("emp_number")] public int EmpNumber { get; set; }
    [Column("tracker_name"), StringLength(200)] public string Name { get; set; } = "";
    [Column("added_date", TypeName = "datetime")] public DateTime? AddedDate { get; set; }
    [Column("added_by")] public int? AddedBy { get; set; }
    [Column("status")] public int? Status { get; set; }
    [Column("modified_date", TypeName = "datetime")] public DateTime? ModifiedDate { get; set; }
}

[Table("ohrm_performance_tracker_log")]
public class PerformanceTrackerLog
{
    public const int StatusActive = 1, StatusDeleted = 2;
    public const string Positive = "1", Negative = "2";

    [Key, Column("id")] public int Id { get; set; }
    [Column("performance_track_id")] public int? TrackerId { get; set; }
    [Column("log"), StringLength(150)] public string? Log { get; set; }
    [Column("comment"), StringLength(3000)] public string? Comment { get; set; }
    [Column("status")] public int? Status { get; set; }
    [Column("added_date", TypeName = "datetime")] public DateTime? AddedDate { get; set; }
    [Column("modified_date", TypeName = "datetime")] public DateTime? ModifiedDate { get; set; }
    /// <summary>emp_number reviewer yang menulis log.</summary>
    [Column("reviewer_id")] public int? ReviewerEmpNumber { get; set; }
    [Column("achievement"), StringLength(45)] public string? Achievement { get; set; }
    [Column("user_id")] public int? UserId { get; set; }
}
