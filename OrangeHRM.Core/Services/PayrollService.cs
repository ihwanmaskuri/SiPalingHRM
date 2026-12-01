using System.Globalization;
using Microsoft.EntityFrameworkCore;
using OrangeHRM.Core.Models;
using OrangeHRM.Data;
using OrangeHRM.Entities;

namespace OrangeHRM.Core.Services;

public interface IPayrollService
{
    Task<List<EmpBasicSalary>> GetEmployeeSalariesAsync(int empNumber, CancellationToken ct = default);
    Task<EmpBasicSalary?> GetSalaryByIdAsync(int id, CancellationToken ct = default);
    Task<EmpBasicSalary> SaveSalaryAsync(SalaryInput input, CancellationToken ct = default);
    Task<bool> DeleteSalaryAsync(int id, CancellationToken ct = default);
    Task<List<PayPeriod>> GetPayPeriodsAsync(CancellationToken ct = default);
    Task<List<CurrencyType>> GetCurrenciesAsync(CancellationToken ct = default);

    /// <summary>Parse kolom ebsal_basic_salary (teks) menjadi angka. Null bila bukan angka (mis. terenkripsi).</summary>
    static decimal? ParseAmount(string? raw) =>
        decimal.TryParse(raw, NumberStyles.Number, CultureInfo.InvariantCulture, out var d) ? d : null;
}

public class PayrollService(OrangeHRMContext db) : IPayrollService
{
    public Task<List<EmpBasicSalary>> GetEmployeeSalariesAsync(int empNumber, CancellationToken ct = default) =>
        db.EmpBasicSalaries.AsNoTracking()
            .Include(s => s.PayPeriod)
            .Include(s => s.Currency)
            .Include(s => s.DirectDebit)
            .Where(s => s.EmpNumber == empNumber)
            .OrderBy(s => s.SalaryComponent)
            .ToListAsync(ct);

    public Task<EmpBasicSalary?> GetSalaryByIdAsync(int id, CancellationToken ct = default) =>
        db.EmpBasicSalaries.AsNoTracking()
            .Include(s => s.PayPeriod)
            .Include(s => s.Currency)
            .FirstOrDefaultAsync(s => s.Id == id, ct);

    public async Task<EmpBasicSalary> SaveSalaryAsync(SalaryInput input, CancellationToken ct = default)
    {
        if (input.Amount is null or < 0m) throw new BusinessRuleException("Amount wajib diisi dan tidak boleh negatif.");
        if (!await db.Employees.AnyAsync(e => e.EmpNumber == input.EmpNumber && e.PurgedAt == null, ct))
            throw new BusinessRuleException("Employee tidak ditemukan.");
        if (!await db.CurrencyTypes.AnyAsync(c => c.CurrencyId == input.CurrencyId, ct))
            throw new BusinessRuleException("Currency tidak valid.");
        var payPeriod = string.IsNullOrWhiteSpace(input.PayPeriodCode) ? null : input.PayPeriodCode;
        if (payPeriod is not null && !await db.PayPeriods.AnyAsync(p => p.Code == payPeriod, ct))
            throw new BusinessRuleException("Pay frequency tidak valid.");

        EmpBasicSalary entity;
        if (input.Id == 0)
        {
            entity = new EmpBasicSalary { EmpNumber = input.EmpNumber };
            db.EmpBasicSalaries.Add(entity);
        }
        else
        {
            entity = await db.EmpBasicSalaries.FirstOrDefaultAsync(s => s.Id == input.Id && s.EmpNumber == input.EmpNumber, ct)
                     ?? throw new BusinessRuleException("Data gaji tidak ditemukan.");
        }

        entity.SalaryComponent = input.SalaryComponent.Trim();
        entity.CurrencyId = input.CurrencyId;
        entity.PayPeriodCode = payPeriod;
        entity.BasicSalary = input.Amount.Value.ToString("0.00", CultureInfo.InvariantCulture);
        entity.Comments = string.IsNullOrWhiteSpace(input.Comments) ? null : input.Comments.Trim();

        await db.SaveChangesAsync(ct);
        return entity;
    }

    public async Task<bool> DeleteSalaryAsync(int id, CancellationToken ct = default)
    {
        var salary = await db.EmpBasicSalaries.Include(s => s.DirectDebit).FirstOrDefaultAsync(s => s.Id == id, ct);
        if (salary is null) return false;
        if (salary.DirectDebit is not null) db.EmpDirectDebits.Remove(salary.DirectDebit);
        db.EmpBasicSalaries.Remove(salary);
        await db.SaveChangesAsync(ct);
        return true;
    }

    public Task<List<PayPeriod>> GetPayPeriodsAsync(CancellationToken ct = default) =>
        db.PayPeriods.AsNoTracking().OrderBy(p => p.Name).ToListAsync(ct);

    public Task<List<CurrencyType>> GetCurrenciesAsync(CancellationToken ct = default) =>
        db.CurrencyTypes.AsNoTracking().OrderBy(c => c.CurrencyName).ToListAsync(ct);
}
