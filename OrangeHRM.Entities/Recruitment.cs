using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace OrangeHRM.Entities;

[Table("ohrm_job_vacancy")]
public class JobVacancy
{
    [Key, Column("id")]
    public int Id { get; set; }

    [Column("job_title_code")]
    [Display(Name = "Job Title")]
    public int JobTitleId { get; set; }

    [Column("hiring_manager_id")]
    [Display(Name = "Hiring Manager")]
    public int? HiringManagerId { get; set; }

    [Required, Column("name"), StringLength(100)]
    [Display(Name = "Vacancy Name")]
    public string Name { get; set; } = string.Empty;

    [Column("description")]
    public string? Description { get; set; }

    [Column("no_of_positions"), Range(1, 999)]
    [Display(Name = "Number of Positions")]
    public int? NumberOfPositions { get; set; }

    /// <summary>true = Active, false = Closed.</summary>
    [Column("status")]
    [Display(Name = "Active")]
    public bool Status { get; set; } = true;

    [Column("published_in_feed")]
    [Display(Name = "Publish in RSS Feed")]
    public bool PublishedInFeed { get; set; }

    [Column("defined_time")]
    public DateTime DefinedTime { get; set; }

    [Column("updated_time")]
    public DateTime UpdatedTime { get; set; }

    public JobTitle? JobTitle { get; set; }
    public Employee? HiringManager { get; set; }
}

[Table("ohrm_job_candidate")]
public class JobCandidate
{
    [Key, Column("id")]
    public int Id { get; set; }

    [Required, Column("first_name"), StringLength(30)]
    public string FirstName { get; set; } = string.Empty;

    [Column("middle_name"), StringLength(30)]
    public string? MiddleName { get; set; }

    [Required, Column("last_name"), StringLength(30)]
    public string LastName { get; set; } = string.Empty;

    [Required, Column("email"), StringLength(100), EmailAddress]
    public string Email { get; set; } = string.Empty;

    [Column("contact_number"), StringLength(30)]
    public string? ContactNumber { get; set; }

    [Column("status")]
    public int Status { get; set; } = 1;

    [Column("comment")]
    public string? Comment { get; set; }

    /// <summary>1 = manual, 2 = online.</summary>
    [Column("mode_of_application")]
    public int ModeOfApplication { get; set; } = 1;

    [Column("date_of_application", TypeName = "date")]
    public DateTime DateOfApplication { get; set; }

    [Column("cv_file_id")]
    public int? CvFileId { get; set; }

    [Column("keywords"), StringLength(255)]
    public string? Keywords { get; set; }

    [Column("added_person")]
    public int? AddedPerson { get; set; }

    [Column("consent_to_keep_data")]
    public bool ConsentToKeepData { get; set; }
}
