using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace OrangeHRM.Entities;

[Table("ohrm_user")]
public class User
{
    [Key, Column("id")]
    public int Id { get; set; }

    [Column("user_role_id")]
    public int UserRoleId { get; set; }

    [Column("emp_number")]
    public int? EmpNumber { get; set; }

    [Column("user_name"), StringLength(40)]
    public string? UserName { get; set; }

    /// <summary>Hash bcrypt ($2y$/$2a$/$2b$), kompatibel dengan OrangeHRM PHP.</summary>
    [Column("user_password"), StringLength(255)]
    public string? UserPassword { get; set; }

    [Column("deleted")]
    public bool Deleted { get; set; }

    /// <summary>true = Enabled.</summary>
    [Column("status")]
    public bool Status { get; set; } = true;

    [Column("date_entered")]
    public DateTime? DateEntered { get; set; }

    [Column("date_modified")]
    public DateTime? DateModified { get; set; }

    [Column("modified_user_id")]
    public int? ModifiedUserId { get; set; }

    [Column("created_by")]
    public int? CreatedBy { get; set; }

    public UserRole? UserRole { get; set; }
    public Employee? Employee { get; set; }
}

[Table("ohrm_user_role")]
public class UserRole
{
    [Key, Column("id")]
    public int Id { get; set; }

    [Column("name"), StringLength(255)]
    public string Name { get; set; } = string.Empty;

    [Column("display_name"), StringLength(255)]
    public string DisplayName { get; set; } = string.Empty;

    [Column("is_assignable")]
    public bool? IsAssignable { get; set; }

    [Column("is_predefined")]
    public bool? IsPredefined { get; set; }
}
