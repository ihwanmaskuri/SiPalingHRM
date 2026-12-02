using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace OrangeHRM.Entities;

// Tabel-tabel detail PIM per employee. Kolom yang nullable di DB sengaja tanpa [Required]
// (validasi wajib-isi dilakukan di service) agar data lama yang NULL tetap terbaca.
// Tabel ber-"seqno" memakai composite key (emp_number, seqno).

[Table("hs_hr_emp_emergency_contacts")]
public class EmergencyContact
{
    [Column("emp_number")] public int EmpNumber { get; set; }
    [Column("eec_seqno", TypeName = "decimal(2,0)")] public decimal SeqNo { get; set; }
    [Column("eec_name"), StringLength(100)] public string? Name { get; set; }
    [Column("eec_relationship"), StringLength(100)] public string? Relationship { get; set; }
    [Column("eec_home_no"), StringLength(100), Display(Name = "Home Telephone")] public string? HomePhone { get; set; }
    [Column("eec_mobile_no"), StringLength(100), Display(Name = "Mobile")] public string? MobilePhone { get; set; }
    [Column("eec_office_no"), StringLength(100), Display(Name = "Work Telephone")] public string? OfficePhone { get; set; }
}

[Table("hs_hr_emp_dependents")]
public class Dependent
{
    public const string Child = "child";
    public const string Other = "other";

    [Column("emp_number")] public int EmpNumber { get; set; }
    [Column("ed_seqno", TypeName = "decimal(2,0)")] public decimal SeqNo { get; set; }
    [Column("ed_name"), StringLength(100)] public string? Name { get; set; }
    /// <summary>child | other</summary>
    [Column("ed_relationship_type"), StringLength(5)] public string? RelationshipType { get; set; }
    /// <summary>Diisi bila RelationshipType = other.</summary>
    [Column("ed_relationship"), StringLength(100)] public string? Relationship { get; set; }
    [Column("ed_date_of_birth", TypeName = "date"), DataType(DataType.Date), Display(Name = "Date of Birth")] public DateTime? DateOfBirth { get; set; }
}

/// <summary>Paspor / visa (tab Immigration). Type: 1 = Passport, 2 = Visa.</summary>
[Table("hs_hr_emp_passport")]
public class ImmigrationRecord
{
    [Column("emp_number")] public int EmpNumber { get; set; }
    [Column("ep_seqno", TypeName = "decimal(2,0)")] public decimal SeqNo { get; set; }
    [Required, Column("ep_passport_num"), StringLength(100), Display(Name = "Number")] public string Number { get; set; } = string.Empty;
    [Column("ep_passportissueddate"), DataType(DataType.Date), Display(Name = "Issued Date")] public DateTime? IssuedDate { get; set; }
    [Column("ep_passportexpiredate"), DataType(DataType.Date), Display(Name = "Expiry Date")] public DateTime? ExpiryDate { get; set; }
    [Column("ep_comments"), StringLength(255)] public string? Comments { get; set; }
    [Column("ep_passport_type_flg"), Display(Name = "Document")] public short? Type { get; set; }
    [Column("ep_i9_status"), StringLength(100), Display(Name = "Eligible Status")] public string? EligibleStatus { get; set; }
    [Column("ep_i9_review_date", TypeName = "date"), DataType(DataType.Date), Display(Name = "Eligible Review Date")] public DateTime? ReviewDate { get; set; }
    [Column("cou_code"), StringLength(6), Display(Name = "Issued By")] public string? CountryCode { get; set; }
}

[Table("hs_hr_emp_work_experience")]
public class WorkExperience
{
    [Column("emp_number")] public int EmpNumber { get; set; }
    [Column("eexp_seqno", TypeName = "decimal(10,0)")] public decimal SeqNo { get; set; }
    [Column("eexp_employer"), StringLength(100), Display(Name = "Company")] public string? Employer { get; set; }
    [Column("eexp_jobtit"), StringLength(120), Display(Name = "Job Title")] public string? JobTitle { get; set; }
    [Column("eexp_from_date"), DataType(DataType.Date), Display(Name = "From")] public DateTime? FromDate { get; set; }
    [Column("eexp_to_date"), DataType(DataType.Date), Display(Name = "To")] public DateTime? ToDate { get; set; }
    [Column("eexp_comments"), StringLength(200)] public string? Comments { get; set; }
    [Column("eexp_internal")] public int? Internal { get; set; }
}

[Table("ohrm_emp_education")]
public class EmpEducation
{
    [Key, Column("id")] public int Id { get; set; }
    [Column("emp_number")] public int EmpNumber { get; set; }
    [Column("education_id"), Display(Name = "Level")] public int EducationId { get; set; }
    [Column("institute"), StringLength(100)] public string? Institute { get; set; }
    [Column("major"), StringLength(100), Display(Name = "Major/Specialization")] public string? Major { get; set; }
    [Column("year", TypeName = "decimal(4,0)")] public decimal? Year { get; set; }
    [Column("score"), StringLength(25), Display(Name = "GPA/Score")] public string? Score { get; set; }
    [Column("start_date", TypeName = "date"), DataType(DataType.Date), Display(Name = "Start Date")] public DateTime? StartDate { get; set; }
    [Column("end_date", TypeName = "date"), DataType(DataType.Date), Display(Name = "End Date")] public DateTime? EndDate { get; set; }

    public Education? Education { get; set; }
}

[Table("hs_hr_emp_skill")]
public class EmpSkill
{
    [Column("emp_number")] public int EmpNumber { get; set; }
    [Column("skill_id")] public int SkillId { get; set; }
    [Column("years_of_exp", TypeName = "decimal(2,0)"), Display(Name = "Years of Experience")] public decimal? YearsOfExperience { get; set; }
    [Column("comments"), StringLength(100)] public string Comments { get; set; } = string.Empty;

    public Skill? Skill { get; set; }
}

/// <summary>Fluency: 1 Writing, 2 Speaking, 3 Reading. Competency: 1 Poor, 2 Basic, 3 Good, 4 Mother Tongue.</summary>
[Table("hs_hr_emp_language")]
public class EmpLanguage
{
    [Column("emp_number")] public int EmpNumber { get; set; }
    [Column("lang_id")] public int LanguageId { get; set; }
    [Column("fluency")] public short Fluency { get; set; }
    [Column("competency")] public short? Competency { get; set; }
    [Column("comments"), StringLength(100)] public string? Comments { get; set; }

    public Language? Language { get; set; }

    public static readonly IReadOnlyDictionary<short, string> Fluencies = new Dictionary<short, string> { [1] = "Writing", [2] = "Speaking", [3] = "Reading" };
    public static readonly IReadOnlyDictionary<short, string> Competencies = new Dictionary<short, string> { [1] = "Poor", [2] = "Basic", [3] = "Good", [4] = "Mother Tongue" };
}

[Table("ohrm_emp_license")]
public class EmpLicense
{
    [Column("emp_number")] public int EmpNumber { get; set; }
    [Column("license_id")] public int LicenseId { get; set; }
    [Column("license_no"), StringLength(50), Display(Name = "License Number")] public string? LicenseNumber { get; set; }
    [Column("license_issued_date", TypeName = "date"), DataType(DataType.Date), Display(Name = "Issued Date")] public DateTime? IssuedDate { get; set; }
    [Column("license_expiry_date", TypeName = "date"), DataType(DataType.Date), Display(Name = "Expiry Date")] public DateTime? ExpiryDate { get; set; }

    public License? License { get; set; }
}

[Table("hs_hr_emp_member_detail")]
public class EmpMembership
{
    [Key, Column("id")] public int Id { get; set; }
    [Column("emp_number")] public int EmpNumber { get; set; }
    [Column("membship_code"), Display(Name = "Membership")] public int MembershipId { get; set; }
    /// <summary>Company | Individual</summary>
    [Column("ememb_subscript_ownership"), StringLength(20), Display(Name = "Subscription Paid By")] public string? PaidBy { get; set; }
    [Column("ememb_subscript_amount", TypeName = "decimal(15,2)"), Display(Name = "Subscription Amount")] public decimal? Amount { get; set; }
    [Column("ememb_subs_currency"), StringLength(20)] public string? Currency { get; set; }
    [Column("ememb_commence_date", TypeName = "date"), DataType(DataType.Date), Display(Name = "Commence Date")] public DateTime? CommenceDate { get; set; }
    [Column("ememb_renewal_date", TypeName = "date"), DataType(DataType.Date), Display(Name = "Renewal Date")] public DateTime? RenewalDate { get; set; }

    public Membership? Membership { get; set; }
}

/// <summary>Periode kontrak employee (tab Job).</summary>
[Table("hs_hr_emp_contract_extend")]
public class EmpContract
{
    [Column("emp_number")] public int EmpNumber { get; set; }
    [Column("econ_extend_id", TypeName = "decimal(10,0)")] public decimal SeqNo { get; set; }
    [Column("econ_extend_start_date")] public DateTime? StartDate { get; set; }
    [Column("econ_extend_end_date")] public DateTime? EndDate { get; set; }
}

[Table("ohrm_emp_termination")]
public class EmpTermination
{
    [Key, Column("id")] public int Id { get; set; }
    [Column("emp_number")] public int? EmpNumber { get; set; }
    [Column("reason_id")] public int? ReasonId { get; set; }
    [Column("termination_date", TypeName = "date")] public DateTime TerminationDate { get; set; }
    [Column("note"), StringLength(255)] public string? Note { get; set; }

    public TerminationReason? Reason { get; set; }
}

[Table("ohrm_emp_termination_reason")]
public class TerminationReason : INamedLookup
{
    [Key, Column("id")] public int Id { get; set; }
    [Column("name"), StringLength(100)] public string Name { get; set; } = string.Empty;
}

[Table("ohrm_emp_reporting_method")]
public class ReportingMethod : INamedLookup
{
    [Key, Column("reporting_method_id")] public int Id { get; set; }
    [Required, Column("reporting_method_name"), StringLength(100)] public string Name { get; set; } = string.Empty;
}
