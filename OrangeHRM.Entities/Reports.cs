using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace OrangeHRM.Entities;

/// <summary>Definisi laporan. PIM report: report_group_id = 3, type = PIM_DEFINED.</summary>
[Table("ohrm_report")]
public class Report
{
    public const long PimReportGroup = 3;
    public const string PimType = "PIM_DEFINED";

    [Key, Column("report_id")] public long Id { get; set; }
    [Required, Column("name"), StringLength(255)] public string Name { get; set; } = string.Empty;
    [Column("report_group_id")] public long ReportGroupId { get; set; }
    [Column("use_filter_field")] public bool UseFilterField { get; set; }
    [Column("type"), StringLength(255)] public string? Type { get; set; }

    public List<SelectedDisplayField> DisplayFields { get; set; } = new();
    public List<SelectedDisplayFieldGroup> DisplayFieldGroups { get; set; } = new();
    public List<SelectedFilterField> FilterFields { get; set; } = new();
}

[Table("ohrm_selected_display_field")]
public class SelectedDisplayField
{
    [Key, Column("id")] public long Id { get; set; }
    [Column("display_field_id")] public long DisplayFieldId { get; set; }
    [Column("report_id")] public long ReportId { get; set; }
}

/// <summary>Grup kolom yang header-nya ditampilkan (mis. Personal, Job).</summary>
[Table("ohrm_selected_display_field_group")]
public class SelectedDisplayFieldGroup
{
    [Key, Column("id")] public long Id { get; set; }
    [Column("report_id")] public long ReportId { get; set; }
    [Column("display_field_group_id")] public long DisplayFieldGroupId { get; set; }
}

/// <summary>Filter laporan. type: Predefined (disimpan) / Runtime.</summary>
[Table("ohrm_selected_filter_field")]
public class SelectedFilterField
{
    [Column("report_id")] public long ReportId { get; set; }
    [Column("filter_field_id")] public long FilterFieldId { get; set; }
    [Column("filter_field_order")] public long Order { get; set; }
    [Column("value1"), StringLength(255)] public string? Value1 { get; set; }
    [Column("value2"), StringLength(255)] public string? Value2 { get; set; }
    [Column("where_condition"), StringLength(255)] public string? WhereCondition { get; set; }
    [Required, Column("type"), StringLength(255)] public string Type { get; set; } = "Predefined";
}
