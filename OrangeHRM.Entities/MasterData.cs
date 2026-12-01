using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace OrangeHRM.Entities;

/// <summary>Master data sederhana (id + name) di menu Admin.</summary>
public interface INamedLookup
{
    int Id { get; set; }
    string Name { get; set; }
}

/// <summary>Master data yang juga punya deskripsi (mis. Skill).</summary>
public interface IDescribedLookup : INamedLookup
{
    string? Description { get; set; }
}

[Table("ohrm_employment_status")]
public class EmploymentStatus : INamedLookup
{
    [Key, Column("id")] public int Id { get; set; }
    [Required, Column("name"), StringLength(60)] public string Name { get; set; } = string.Empty;
}

[Table("ohrm_job_category")]
public class JobCategory : INamedLookup
{
    [Key, Column("id")] public int Id { get; set; }
    [Required, Column("name"), StringLength(60)] public string Name { get; set; } = string.Empty;
}

[Table("ohrm_nationality")]
public class Nationality : INamedLookup
{
    [Key, Column("id")] public int Id { get; set; }
    [Required, Column("name"), StringLength(100)] public string Name { get; set; } = string.Empty;
}

[Table("ohrm_skill")]
public class Skill : IDescribedLookup
{
    [Key, Column("id")] public int Id { get; set; }
    [Required, Column("name"), StringLength(120)] public string Name { get; set; } = string.Empty;
    [Column("description"), StringLength(400)] public string? Description { get; set; }
}

[Table("ohrm_education")]
public class Education : INamedLookup
{
    [Key, Column("id")] public int Id { get; set; }
    [Required, Column("name"), StringLength(100)] public string Name { get; set; } = string.Empty;
}

[Table("ohrm_license")]
public class License : INamedLookup
{
    [Key, Column("id")] public int Id { get; set; }
    [Required, Column("name"), StringLength(100)] public string Name { get; set; } = string.Empty;
}

[Table("ohrm_language")]
public class Language : INamedLookup
{
    [Key, Column("id")] public int Id { get; set; }
    [Required, Column("name"), StringLength(120)] public string Name { get; set; } = string.Empty;
}

[Table("ohrm_membership")]
public class Membership : INamedLookup
{
    [Key, Column("id")] public int Id { get; set; }
    [Required, Column("name"), StringLength(100)] public string Name { get; set; } = string.Empty;
}

[Table("ohrm_pay_grade")]
public class PayGrade : INamedLookup
{
    [Key, Column("id")] public int Id { get; set; }
    [Required, Column("name"), StringLength(60)] public string Name { get; set; } = string.Empty;

    public List<PayGradeCurrency> Currencies { get; set; } = new();
}

/// <summary>Rentang gaji per mata uang untuk satu pay grade.</summary>
[Table("ohrm_pay_grade_currency")]
public class PayGradeCurrency
{
    [Column("pay_grade_id")] public int PayGradeId { get; set; }

    [Required, Column("currency_id"), StringLength(3)]
    [Display(Name = "Currency")]
    public string CurrencyId { get; set; } = string.Empty;

    [Column("min_salary"), Display(Name = "Minimum Salary")]
    public double? MinSalary { get; set; }

    [Column("max_salary"), Display(Name = "Maximum Salary")]
    public double? MaxSalary { get; set; }

    public CurrencyType? Currency { get; set; }
}

[Table("ohrm_work_shift")]
public class WorkShift
{
    [Key, Column("id")] public int Id { get; set; }

    [Required, Column("name"), StringLength(250), Display(Name = "Shift Name")]
    public string Name { get; set; } = string.Empty;

    [Column("hours_per_day", TypeName = "decimal(4,2)"), Display(Name = "Hours Per Day")]
    public decimal HoursPerDay { get; set; }

    [Column("start_time"), Display(Name = "From")]
    public TimeSpan StartTime { get; set; } = new(9, 0, 0);

    [Column("end_time"), Display(Name = "To")]
    public TimeSpan EndTime { get; set; } = new(17, 0, 0);
}

[Table("hs_hr_country")]
public class Country
{
    [Key, Column("cou_code"), StringLength(2)] public string Code { get; set; } = string.Empty;
    [Column("name"), StringLength(80)] public string Name { get; set; } = string.Empty;
    [Column("cou_name"), StringLength(80)] public string DisplayName { get; set; } = string.Empty;
    [Column("iso3"), StringLength(3)] public string? Iso3 { get; set; }
    [Column("numcode")] public short? NumCode { get; set; }
}

[Table("hs_hr_province")]
public class Province
{
    [Key, Column("id")] public int Id { get; set; }
    [Column("province_name"), StringLength(40)] public string Name { get; set; } = string.Empty;
    [Column("province_code"), StringLength(2)] public string Code { get; set; } = string.Empty;
    [Column("cou_code"), StringLength(2)] public string CountryCode { get; set; } = string.Empty;
}

/// <summary>Lokasi kerja employee (many-to-many hs_hr_employee - ohrm_location).</summary>
[Table("hs_hr_emp_locations")]
public class EmpLocation
{
    [Column("emp_number")] public int EmpNumber { get; set; }
    [Column("location_id")] public int LocationId { get; set; }
}
