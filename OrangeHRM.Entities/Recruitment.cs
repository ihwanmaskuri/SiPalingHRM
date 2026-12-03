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

/// <summary>Lamaran kandidat ke sebuah vacancy (OrangeHRM 5: satu kandidat maksimal satu vacancy).</summary>
[Table("ohrm_job_candidate_vacancy")]
public class JobCandidateVacancy
{
    [Key, Column("id")] public int Id { get; set; }
    [Column("candidate_id")] public int CandidateId { get; set; }
    [Column("vacancy_id")] public int VacancyId { get; set; }
    /// <summary>Lihat <see cref="RecruitmentStatus"/>.</summary>
    [Column("status"), StringLength(100)] public string Status { get; set; } = RecruitmentStatus.ApplicationInitiated;
    [Column("applied_date", TypeName = "date")] public DateTime AppliedDate { get; set; }
}

[Table("ohrm_job_candidate_history")]
public class JobCandidateHistory
{
    [Key, Column("id")] public int Id { get; set; }
    [Column("candidate_id")] public int CandidateId { get; set; }
    [Column("vacancy_id")] public int? VacancyId { get; set; }
    [Column("candidate_vacancy_name"), StringLength(255)] public string? CandidateVacancyName { get; set; }
    [Column("interview_id")] public int? InterviewId { get; set; }
    /// <summary>Lihat <see cref="RecruitmentAction"/>.</summary>
    [Column("action")] public int Action { get; set; }
    [Column("performed_by")] public int? PerformedBy { get; set; }
    [Column("performed_date")] public DateTime PerformedDate { get; set; }
    [Column("note")] public string? Note { get; set; }
    [Column("interviewers"), StringLength(255)] public string? Interviewers { get; set; }
}

[Table("ohrm_job_candidate_attachment")]
public class JobCandidateAttachment
{
    public const int TypeResume = 1;

    [Key, Column("id")] public int Id { get; set; }
    [Column("candidate_id")] public int CandidateId { get; set; }
    [Column("file_name"), StringLength(200)] public string FileName { get; set; } = "";
    [Column("file_type"), StringLength(200)] public string? FileType { get; set; }
    [Column("file_size")] public int FileSize { get; set; }
    [Column("file_content")] public byte[]? FileContent { get; set; }
    [Column("attachment_type")] public int? AttachmentType { get; set; }
}

[Table("ohrm_job_interview")]
public class JobInterview
{
    [Key, Column("id")] public int Id { get; set; }
    [Column("candidate_vacancy_id")] public int? CandidateVacancyId { get; set; }
    [Column("candidate_id")] public int? CandidateId { get; set; }
    [Column("interview_name"), StringLength(100)] public string Name { get; set; } = "";
    [Column("interview_date", TypeName = "date")] public DateTime? Date { get; set; }
    [Column("interview_time")] public TimeSpan? Time { get; set; }
    [Column("note")] public string? Note { get; set; }
}

public static class RecruitmentStatus
{
    public const string ApplicationInitiated = "APPLICATION INITIATED", Shortlisted = "SHORTLISTED", Rejected = "REJECTED",
        InterviewScheduled = "INTERVIEW SCHEDULED", InterviewPassed = "INTERVIEW PASSED", InterviewFailed = "INTERVIEW FAILED",
        JobOffered = "JOB OFFERED", OfferDeclined = "OFFER DECLINED", Hired = "HIRED";
}

/// <summary>Kode aksi (ohrm_workflow_state_machine workflow 2 + ohrm_job_candidate_history.action).</summary>
public static class RecruitmentAction
{
    public const int AttachVacancy = 1, Shortlist = 2, Reject = 3, ScheduleInterview = 4, MarkPassed = 5, MarkFailed = 6,
        OfferJob = 7, DeclineOffer = 8, Hire = 9, VacancyRemoved = 15, Added = 16, Applied = 17;

    public static string ResultingStatus(int action) => action switch
    {
        AttachVacancy => RecruitmentStatus.ApplicationInitiated,
        Shortlist => RecruitmentStatus.Shortlisted,
        Reject => RecruitmentStatus.Rejected,
        ScheduleInterview => RecruitmentStatus.InterviewScheduled,
        MarkPassed => RecruitmentStatus.InterviewPassed,
        MarkFailed => RecruitmentStatus.InterviewFailed,
        OfferJob => RecruitmentStatus.JobOffered,
        DeclineOffer => RecruitmentStatus.OfferDeclined,
        Hire => RecruitmentStatus.Hired,
        _ => throw new ArgumentOutOfRangeException(nameof(action)),
    };

    public static string Label(int action) => action switch
    {
        AttachVacancy => "Assigned Vacancy",
        Shortlist => "Shortlisted",
        Reject => "Rejected",
        ScheduleInterview => "Interview Scheduled",
        MarkPassed => "Interview Passed",
        MarkFailed => "Interview Failed",
        OfferJob => "Job Offered",
        DeclineOffer => "Offer Declined",
        Hire => "Hired",
        VacancyRemoved => "Removed from Vacancy",
        Added => "Added",
        Applied => "Applied",
        _ => action.ToString(),
    };

    /// <summary>Label tombol aksi.</summary>
    public static string Button(int action) => action switch
    {
        Shortlist => "Shortlist",
        Reject => "Reject",
        ScheduleInterview => "Schedule Interview",
        MarkPassed => "Mark Interview Passed",
        MarkFailed => "Mark Interview Failed",
        OfferJob => "Offer Job",
        DeclineOffer => "Offer Declined",
        Hire => "Hire",
        _ => Label(action),
    };
}
