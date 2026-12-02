using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace OrangeHRM.Entities;

/// <summary>Lampiran employee per tab PIM (kolom screen: personal, contact, job, ...).</summary>
[Table("hs_hr_emp_attachment")]
public class EmpAttachment
{
    [Column("emp_number")] public int EmpNumber { get; set; }
    [Column("eattach_id")] public int AttachId { get; set; }
    [Column("eattach_desc"), StringLength(200)] public string? Description { get; set; }
    [Column("eattach_filename"), StringLength(100)] public string? FileName { get; set; }
    [Column("eattach_size")] public int? Size { get; set; }
    [Column("eattach_attachment")] public byte[]? Content { get; set; }
    [Column("eattach_type"), StringLength(200)] public string? ContentType { get; set; }
    [Column("screen"), StringLength(100)] public string? Screen { get; set; }
    [Column("attached_by")] public int? AttachedBy { get; set; }
    [Column("attached_by_name"), StringLength(200)] public string? AttachedByName { get; set; }
    [Column("attached_time")] public DateTime? AttachedTime { get; set; }
}

/// <summary>Foto profil employee (satu per employee).</summary>
[Table("hs_hr_emp_picture")]
public class EmpPicture
{
    [Key, Column("emp_number"), DatabaseGenerated(DatabaseGeneratedOption.None)] public int EmpNumber { get; set; }
    [Column("epic_picture")] public byte[]? Picture { get; set; }
    [Column("epic_filename"), StringLength(100)] public string? FileName { get; set; }
    [Column("epic_type"), StringLength(50)] public string? ContentType { get; set; }
    [Column("epic_file_size"), StringLength(20)] public string? FileSize { get; set; }
    [Column("epic_file_width"), StringLength(20)] public string? Width { get; set; }
    [Column("epic_file_height"), StringLength(20)] public string? Height { get; set; }
}

/// <summary>
/// Definisi custom field PIM (maks. 10). field_num 1..10 = kolom hs_hr_employee.custom1..custom10.
/// type: 0 = text, 1 = dropdown (pilihan di extra_data, dipisah koma).
/// </summary>
[Table("hs_hr_custom_fields")]
public class CustomField
{
    public const int MaxFields = 10;

    [Key, Column("field_num"), DatabaseGenerated(DatabaseGeneratedOption.None)] public int FieldNum { get; set; }
    [Required, Column("name"), StringLength(250)] public string Name { get; set; } = string.Empty;
    [Column("type")] public int Type { get; set; }
    [Column("screen"), StringLength(100)] public string? Screen { get; set; }
    [Column("extra_data"), StringLength(250)] public string? ExtraData { get; set; }

    [NotMapped]
    public IReadOnlyList<string> Options =>
        (ExtraData ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
}
