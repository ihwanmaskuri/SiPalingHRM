using Microsoft.EntityFrameworkCore;
using OrangeHRM.Data;
using OrangeHRM.Entities;

namespace OrangeHRM.Core.Services;

public interface IPayGradeService
{
    Task<PayGrade?> GetWithCurrenciesAsync(int id, CancellationToken ct = default);
    Task SaveCurrencyAsync(int payGradeId, string currencyId, double? minSalary, double? maxSalary, CancellationToken ct = default);
    Task<bool> DeleteCurrencyAsync(int payGradeId, string currencyId, CancellationToken ct = default);
}

public class PayGradeService(OrangeHRMContext db) : IPayGradeService
{
    public Task<PayGrade?> GetWithCurrenciesAsync(int id, CancellationToken ct = default) =>
        db.PayGrades.AsNoTracking()
            .Include(p => p.Currencies).ThenInclude(c => c.Currency)
            .FirstOrDefaultAsync(p => p.Id == id, ct);

    /// <summary>Tambah atau ubah rentang gaji satu mata uang pada pay grade.</summary>
    public async Task SaveCurrencyAsync(int payGradeId, string currencyId, double? minSalary, double? maxSalary, CancellationToken ct = default)
    {
        if (!await db.PayGrades.AnyAsync(p => p.Id == payGradeId, ct)) throw new BusinessRuleException("Pay grade tidak ditemukan.");
        if (!await db.CurrencyTypes.AnyAsync(c => c.CurrencyId == currencyId, ct)) throw new BusinessRuleException("Currency tidak valid.");
        if (minSalary < 0 || maxSalary < 0) throw new BusinessRuleException("Gaji tidak boleh negatif.");
        if (minSalary.HasValue && maxSalary.HasValue && maxSalary < minSalary)
            throw new BusinessRuleException("Maximum Salary harus lebih besar atau sama dengan Minimum Salary.");

        var row = await db.PayGradeCurrencies.FirstOrDefaultAsync(c => c.PayGradeId == payGradeId && c.CurrencyId == currencyId, ct);
        if (row is null)
        {
            row = new PayGradeCurrency { PayGradeId = payGradeId, CurrencyId = currencyId };
            db.PayGradeCurrencies.Add(row);
        }
        row.MinSalary = minSalary;
        row.MaxSalary = maxSalary;
        await db.SaveChangesAsync(ct);
    }

    public async Task<bool> DeleteCurrencyAsync(int payGradeId, string currencyId, CancellationToken ct = default)
    {
        var row = await db.PayGradeCurrencies.FirstOrDefaultAsync(c => c.PayGradeId == payGradeId && c.CurrencyId == currencyId, ct);
        if (row is null) return false;
        db.PayGradeCurrencies.Remove(row);
        await db.SaveChangesAsync(ct);
        return true;
    }
}
