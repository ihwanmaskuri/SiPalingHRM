using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace OrangeHRM.Entities;

[Table("hs_hr_payperiod")]
public class PayPeriod
{
    [Key, Column("payperiod_code"), StringLength(13)]
    public string Code { get; set; } = string.Empty;

    [Column("payperiod_name"), StringLength(100)]
    public string? Name { get; set; }
}

[Table("hs_hr_currency_type")]
public class CurrencyType
{
    [Key, Column("currency_id"), StringLength(3)]
    public string CurrencyId { get; set; } = string.Empty;

    [Column("code")]
    public int Code { get; set; }

    [Column("currency_name"), StringLength(70)]
    public string CurrencyName { get; set; } = string.Empty;
}

[Table("hs_hr_emp_basicsalary")]
public class EmpBasicSalary
{
    [Key, Column("id")]
    public int Id { get; set; }

    [Column("emp_number")]
    public int EmpNumber { get; set; }

    [Column("sal_grd_code")]
    public int? PayGradeId { get; set; }

    [Required, Column("currency_id"), StringLength(3)]
    [Display(Name = "Currency")]
    public string CurrencyId { get; set; } = string.Empty;

    /// <summary>
    /// Di OrangeHRM kolom ini varchar(512) (bisa terenkripsi bila fitur enkripsi aktif).
    /// Disimpan sebagai teks angka invariant, mis. "15000000.00".
    /// </summary>
    [Column("ebsal_basic_salary", TypeName = "varchar(512)")]
    [Display(Name = "Amount")]
    public string? BasicSalary { get; set; }

    [Column("payperiod_code"), StringLength(13)]
    [Display(Name = "Pay Frequency")]
    public string? PayPeriodCode { get; set; }

    [Column("salary_component"), StringLength(100)]
    [Display(Name = "Salary Component")]
    public string? SalaryComponent { get; set; }

    [Column("comments"), StringLength(255)]
    public string? Comments { get; set; }

    public Employee? Employee { get; set; }
    public PayPeriod? PayPeriod { get; set; }
    public CurrencyType? Currency { get; set; }
    public EmpDirectDebit? DirectDebit { get; set; }
}

[Table("hs_hr_emp_directdebit")]
public class EmpDirectDebit
{
    [Key, Column("id")]
    public int Id { get; set; }

    [Column("salary_id")]
    public int SalaryId { get; set; }

    [Column("dd_routing_num")]
    public int RoutingNumber { get; set; }

    [Required, Column("dd_account"), StringLength(100)]
    public string AccountNumber { get; set; } = string.Empty;

    [Column("dd_amount", TypeName = "decimal(11,2)")]
    public decimal Amount { get; set; }

    /// <summary>CHECKING / SAVINGS</summary>
    [Required, Column("dd_account_type"), StringLength(20)]
    public string AccountType { get; set; } = string.Empty;

    /// <summary>BLANK / PERC / FLAT / FLATMINUS</summary>
    [Required, Column("dd_transaction_type"), StringLength(20)]
    public string TransactionType { get; set; } = string.Empty;
}
