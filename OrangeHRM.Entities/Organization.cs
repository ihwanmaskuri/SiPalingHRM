using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace OrangeHRM.Entities;

[Table("ohrm_job_title")]
public class JobTitle
{
    [Key, Column("id")]
    public int Id { get; set; }

    [Required, Column("job_title"), StringLength(100)]
    [Display(Name = "Job Title")]
    public string Title { get; set; } = string.Empty;

    [Column("job_description"), StringLength(400)]
    public string? Description { get; set; }

    [Column("note"), StringLength(400)]
    public string? Note { get; set; }

    [Column("is_deleted")]
    public bool? IsDeleted { get; set; }
}

/// <summary>Struktur organisasi (nested set: lft/rgt/level).</summary>
[Table("ohrm_subunit")]
public class Subunit
{
    [Key, Column("id")]
    public int Id { get; set; }

    [Required, Column("name"), StringLength(100)]
    public string Name { get; set; } = string.Empty;

    [Column("unit_id"), StringLength(100)]
    public string? UnitId { get; set; }

    [Column("description"), StringLength(400)]
    public string? Description { get; set; }

    [Column("lft")]
    public int? Lft { get; set; }

    [Column("rgt")]
    public int? Rgt { get; set; }

    [Column("level")]
    public int? Level { get; set; }
}

[Table("ohrm_location")]
public class Location
{
    [Key, Column("id")]
    public int Id { get; set; }

    [Required, Column("name"), StringLength(110)]
    public string Name { get; set; } = string.Empty;

    [Required, Column("country_code"), StringLength(3)]
    public string CountryCode { get; set; } = string.Empty;

    [Column("province"), StringLength(60)]
    public string? Province { get; set; }

    [Column("city"), StringLength(60)]
    public string? City { get; set; }

    [Column("address"), StringLength(255)]
    public string? Address { get; set; }

    [Column("zip_code"), StringLength(35)]
    public string? ZipCode { get; set; }

    [Column("phone"), StringLength(35)]
    public string? Phone { get; set; }

    [Column("fax"), StringLength(35)]
    public string? Fax { get; set; }

    [Column("notes"), StringLength(255)]
    public string? Notes { get; set; }
}

/// <summary>Jadwal kerja mingguan: 0 = full day, 4 = half day, 8 = non-working day.</summary>
[Table("ohrm_work_week")]
public class WorkWeek
{
    [Key, Column("id")]
    public long Id { get; set; }

    [Column("operational_country_id")]
    public long? OperationalCountryId { get; set; }

    [Column("mon")] public byte Mon { get; set; }
    [Column("tue")] public byte Tue { get; set; }
    [Column("wed")] public byte Wed { get; set; }
    [Column("thu")] public byte Thu { get; set; }
    [Column("fri")] public byte Fri { get; set; }
    [Column("sat")] public byte Sat { get; set; }
    [Column("sun")] public byte Sun { get; set; }

    public byte ForDay(DayOfWeek day) => day switch
    {
        DayOfWeek.Monday => Mon,
        DayOfWeek.Tuesday => Tue,
        DayOfWeek.Wednesday => Wed,
        DayOfWeek.Thursday => Thu,
        DayOfWeek.Friday => Fri,
        DayOfWeek.Saturday => Sat,
        _ => Sun
    };
}

/// <summary>Hari libur. length: 0 = full day, 4 = half day. recurring: 1 = berulang tiap tahun.</summary>
[Table("ohrm_holiday")]
public class Holiday
{
    [Key, Column("id")]
    public long Id { get; set; }

    [Column("description")]
    public string? Description { get; set; }

    [Column("date", TypeName = "date")]
    public DateTime? Date { get; set; }

    [Column("recurring")]
    public byte? Recurring { get; set; }

    [Column("length")]
    public long? Length { get; set; }

    [Column("operational_country_id")]
    public long? OperationalCountryId { get; set; }
}

/// <summary>Konfigurasi aplikasi key-value (hs_hr_config).</summary>
[Table("hs_hr_config")]
public class ConfigEntry
{
    [Key, Column("name"), StringLength(100)]
    public string Name { get; set; } = string.Empty;

    [Required, Column("value")]
    public string Value { get; set; } = string.Empty;
}
