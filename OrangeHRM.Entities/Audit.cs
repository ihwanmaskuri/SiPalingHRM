using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace OrangeHRM.Entities;

/// <summary>
/// Jejak audit perubahan data (tabel tambahan SiPalingHRM, bukan bawaan OrangeHRM).
/// Dibuat oleh database/05_create_audit_log.sql. Kolom sensitif (password, file) tidak disimpan nilainya.
/// </summary>
[Table("app_audit_log")]
public class AuditLog
{
    public const string ActionInsert = "INSERT", ActionUpdate = "UPDATE", ActionDelete = "DELETE";

    [Key, Column("id")] public long Id { get; set; }
    [Column("occurred_at")] public DateTime OccurredAt { get; set; }
    [Column("user_id")] public int? UserId { get; set; }
    [Column("user_name"), StringLength(100)] public string? UserName { get; set; }
    [Column("emp_number")] public int? EmpNumber { get; set; }
    [Column("action"), StringLength(10)] public string Action { get; set; } = "";
    [Column("entity_name"), StringLength(100)] public string EntityName { get; set; } = "";
    [Column("table_name"), StringLength(128)] public string? TableName { get; set; }
    [Column("entity_key"), StringLength(200)] public string? EntityKey { get; set; }
    /// <summary>JSON: {"kolom": {"old": .., "new": ..}}.</summary>
    [Column("changes")] public string? Changes { get; set; }
    [Column("ip_address"), StringLength(45)] public string? IpAddress { get; set; }
    [Column("request_path"), StringLength(400)] public string? RequestPath { get; set; }
}
