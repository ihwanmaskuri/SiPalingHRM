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
