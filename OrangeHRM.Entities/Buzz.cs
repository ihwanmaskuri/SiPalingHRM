using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace OrangeHRM.Entities;

[Table("ohrm_buzz_post")]
public class BuzzPost
{
    [Key, Column("id")] public long Id { get; set; }
    [Column("employee_number")] public int EmpNumber { get; set; }
    [Column("text")] public string? Text { get; set; }
    [Column("post_time")] public DateTime? PostTime { get; set; }
    [Column("updated_at")] public DateTime? UpdatedAt { get; set; }
    [Column("post_utc_time")] public DateTime PostUtcTime { get; set; }
    [Column("updated_utc_time")] public DateTime? UpdatedUtcTime { get; set; }
}

/// <summary>Item feed Buzz. type 0 = post asli, 1 = share dari post lain.</summary>
[Table("ohrm_buzz_share")]
public class BuzzShare
{
    public const short TypePost = 0, TypeShare = 1;

    [Key, Column("id")] public long Id { get; set; }
    [Column("post_id")] public long PostId { get; set; }
    [Column("employee_number")] public int EmpNumber { get; set; }
    [Column("number_of_likes")] public int? NumberOfLikes { get; set; }
    [Column("number_of_comments")] public int? NumberOfComments { get; set; }
    [Column("share_time")] public DateTime? ShareTime { get; set; }
    [Column("type")] public short Type { get; set; }
    [Column("text")] public string? Text { get; set; }
    [Column("updated_at")] public DateTime? UpdatedAt { get; set; }
    [Column("share_utc_time")] public DateTime ShareUtcTime { get; set; }
    [Column("updated_utc_time")] public DateTime? UpdatedUtcTime { get; set; }
}

[Table("ohrm_buzz_comment")]
public class BuzzComment
{
    [Key, Column("id")] public long Id { get; set; }
    [Column("share_id")] public long ShareId { get; set; }
    [Column("employee_number")] public int EmpNumber { get; set; }
    [Column("number_of_likes")] public int? NumberOfLikes { get; set; }
    [Column("comment_text")] public string? Text { get; set; }
    [Column("comment_time")] public DateTime? CommentTime { get; set; }
    [Column("updated_at")] public DateTime? UpdatedAt { get; set; }
    [Column("comment_utc_time")] public DateTime CommentUtcTime { get; set; }
    [Column("updated_utc_time")] public DateTime? UpdatedUtcTime { get; set; }
}

[Table("ohrm_buzz_like_on_share")]
public class BuzzLikeOnShare
{
    [Key, Column("id")] public long Id { get; set; }
    [Column("share_id")] public long ShareId { get; set; }
    [Column("employee_number")] public int EmpNumber { get; set; }
    [Column("like_time")] public DateTime? LikeTime { get; set; }
    [Column("like_utc_time")] public DateTime LikeUtcTime { get; set; }
}

[Table("ohrm_buzz_like_on_comment")]
public class BuzzLikeOnComment
{
    [Key, Column("id")] public long Id { get; set; }
    [Column("comment_id")] public long CommentId { get; set; }
    [Column("employee_number")] public int EmpNumber { get; set; }
    [Column("like_time")] public DateTime? LikeTime { get; set; }
    [Column("like_utc_time")] public DateTime LikeUtcTime { get; set; }
}

[Table("ohrm_buzz_photo")]
public class BuzzPhoto
{
    [Key, Column("id")] public long Id { get; set; }
    [Column("post_id")] public long PostId { get; set; }
    [Column("photo")] public byte[]? Photo { get; set; }
    [Column("filename"), StringLength(100)] public string? FileName { get; set; }
    [Column("file_type"), StringLength(50)] public string? FileType { get; set; }
    [Column("size"), StringLength(20)] public string? Size { get; set; }
    [Column("width"), StringLength(20)] public string? Width { get; set; }
    [Column("height"), StringLength(20)] public string? Height { get; set; }
}
