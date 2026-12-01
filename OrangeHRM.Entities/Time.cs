using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace OrangeHRM.Entities;

[Table("ohrm_attendance_record")]
public class AttendanceRecord
{
    public const string StatePunchedIn = "PUNCHED IN";
    public const string StatePunchedOut = "PUNCHED OUT";

    [Key, Column("id")]
    public long Id { get; set; }

    /// <summary>Berisi emp_number (bigint di DB).</summary>
    [Column("employee_id")]
    public long EmpNumber { get; set; }

    [Column("punch_in_utc_time")]
    public DateTime? PunchInUtcTime { get; set; }

    [Column("punch_in_note"), StringLength(255)]
    public string? PunchInNote { get; set; }

    [Column("punch_in_time_offset"), StringLength(255)]
    public string? PunchInTimeOffset { get; set; }

    [Column("punch_in_user_time")]
    public DateTime? PunchInUserTime { get; set; }

    [Column("punch_in_timezone_name"), StringLength(100)]
    public string? PunchInTimezoneName { get; set; }

    [Column("punch_out_utc_time")]
    public DateTime? PunchOutUtcTime { get; set; }

    [Column("punch_out_note"), StringLength(255)]
    public string? PunchOutNote { get; set; }

    [Column("punch_out_time_offset"), StringLength(255)]
    public string? PunchOutTimeOffset { get; set; }

    [Column("punch_out_user_time")]
    public DateTime? PunchOutUserTime { get; set; }

    [Column("punch_out_timezone_name"), StringLength(100)]
    public string? PunchOutTimezoneName { get; set; }

    [Required, Column("state"), StringLength(255)]
    public string State { get; set; } = StatePunchedIn;
}
