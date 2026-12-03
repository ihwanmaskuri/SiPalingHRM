using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace OrangeHRM.Entities;

/// <summary>Informasi umum organisasi (satu baris).</summary>
[Table("ohrm_organization_gen_info")]
public class OrganizationInfo
{
    [Key, Column("id")] public int Id { get; set; }

    [Required, Column("name"), StringLength(100), Display(Name = "Organization Name")]
    public string Name { get; set; } = string.Empty;

    [Column("tax_id"), StringLength(30), Display(Name = "Tax Id")] public string? TaxId { get; set; }
    [Column("registration_number"), StringLength(30), Display(Name = "Registration Number")] public string? RegistrationNumber { get; set; }
    [Column("phone"), StringLength(30)] public string? Phone { get; set; }
    [Column("fax"), StringLength(30)] public string? Fax { get; set; }
    [Column("email"), StringLength(30), EmailAddress] public string? Email { get; set; }
    [Column("country"), StringLength(30)] public string? Country { get; set; }
    [Column("province"), StringLength(30), Display(Name = "State/Province")] public string? Province { get; set; }
    [Column("city"), StringLength(30)] public string? City { get; set; }
    [Column("zip_code"), StringLength(30), Display(Name = "Zip/Postal Code")] public string? ZipCode { get; set; }
    [Column("street1"), StringLength(100), Display(Name = "Address Street 1")] public string? Street1 { get; set; }
    [Column("street2"), StringLength(100), Display(Name = "Address Street 2")] public string? Street2 { get; set; }
    [Column("note"), StringLength(255), Display(Name = "Notes")] public string? Note { get; set; }
}

/// <summary>Konfigurasi pengiriman email (satu baris). mail_type: smtp | sendmail.</summary>
[Table("ohrm_email_configuration")]
public class EmailConfiguration
{
    [Key, Column("id")] public int Id { get; set; }
    [Column("mail_type"), StringLength(50)] public string? MailType { get; set; }
    [Required, Column("sent_as"), StringLength(250)] public string SentAs { get; set; } = string.Empty;
    [Column("smtp_host"), StringLength(250)] public string? SmtpHost { get; set; }
    [Column("smtp_port")] public int? SmtpPort { get; set; }
    [Column("smtp_username"), StringLength(250)] public string? SmtpUsername { get; set; }
    [Column("smtp_password"), StringLength(512)] public string? SmtpPassword { get; set; }
    /// <summary>none | login</summary>
    [Column("smtp_auth_type"), StringLength(50)] public string? SmtpAuthType { get; set; }
    /// <summary>none | ssl | tls</summary>
    [Column("smtp_security_type"), StringLength(50)] public string? SmtpSecurityType { get; set; }
}

/// <summary>Jenis notifikasi email yang bisa di-subscribe (mis. Leave Applications).</summary>
[Table("ohrm_email_notification")]
public class EmailNotification
{
    [Key, Column("id")] public int Id { get; set; }
    [Required, Column("name"), StringLength(100)] public string Name { get; set; } = string.Empty;
    [Column("is_enable")] public int IsEnable { get; set; }

    public List<EmailSubscriber> Subscribers { get; set; } = new();
}

[Table("ohrm_email_subscriber")]
public class EmailSubscriber
{
    [Key, Column("id")] public int Id { get; set; }
    [Column("notification_id")] public int NotificationId { get; set; }
    [Required, Column("name"), StringLength(100)] public string Name { get; set; } = string.Empty;
    [Required, Column("email"), StringLength(100), EmailAddress] public string Email { get; set; } = string.Empty;
}

[Table("ohrm_i18n_language")]
public class I18nLanguage
{
    [Key, Column("id")] public int Id { get; set; }
    [Column("name"), StringLength(255)] public string? Name { get; set; }
    [Required, Column("code"), StringLength(100)] public string Code { get; set; } = string.Empty;
    [Column("enabled")] public int? Enabled { get; set; }
    /// <summary>1 = bahasa sudah ditambahkan (dipakai) di instalasi ini.</summary>
    [Column("added")] public int? Added { get; set; }
    [Column("modified_at")] public DateTime? ModifiedAt { get; set; }
}

/// <summary>Antrian email keluar; dikirim oleh MailQueueWorker (pengganti cron OrangeHRM).</summary>
[Table("ohrm_mail_queue")]
public class MailQueueItem
{
    public const string Pending = "pending", Sent = "sent", Failed = "failed";

    [Key, Column("id")] public int Id { get; set; }
    /// <summary>Alamat penerima dipisah koma.</summary>
    [Column("to_list")] public string ToList { get; set; } = "";
    [Column("cc_list")] public string? CcList { get; set; }
    [Column("bcc_list")] public string? BccList { get; set; }
    [Column("subject"), StringLength(1000)] public string? Subject { get; set; }
    [Column("body")] public string Body { get; set; } = "";
    [Column("created_at")] public DateTime CreatedAt { get; set; }
    [Column("sent_at")] public DateTime? SentAt { get; set; }
    [Column("status"), StringLength(12)] public string? Status { get; set; }
    [Column("content_type"), StringLength(20)] public string? ContentType { get; set; }
}

[Table("ohrm_i18n_group")]
public class I18nGroup
{
    [Key, Column("id")] public int Id { get; set; }
    [Column("name"), StringLength(255)] public string? Name { get; set; }
    [Column("title"), StringLength(255)] public string? Title { get; set; }
}

/// <summary>Teks sumber (bahasa Inggris). unit_id unik per group.</summary>
[Table("ohrm_i18n_lang_string")]
public class I18nLangString
{
    [Key, Column("id")] public int Id { get; set; }
    [Column("unit_id"), StringLength(255)] public string? UnitId { get; set; }
    [Column("group_id")] public int? GroupId { get; set; }
    [Column("value")] public string? Value { get; set; }
    [Column("note")] public string? Note { get; set; }
    [Column("version"), StringLength(20)] public string? Version { get; set; }
}

[Table("ohrm_i18n_translate")]
public class I18nTranslate
{
    [Key, Column("id")] public int Id { get; set; }
    [Column("lang_string_id")] public int? LangStringId { get; set; }
    [Column("language_id")] public int? LanguageId { get; set; }
    [Column("value")] public string? Value { get; set; }
    [Column("customized")] public int? Customized { get; set; }
    [Column("version"), StringLength(20)] public string? Version { get; set; }
    [Column("modified_at")] public DateTime? ModifiedAt { get; set; }
}
