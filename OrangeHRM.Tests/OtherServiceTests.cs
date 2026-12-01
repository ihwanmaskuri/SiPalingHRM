using OrangeHRM.Core;
using OrangeHRM.Core.Models;
using OrangeHRM.Core.Services;
using OrangeHRM.Entities;

namespace OrangeHRM.Tests;

public class PayrollServiceTests
{
    [Fact]
    public async Task SaveSalary_StoresInvariantAmount()
    {
        await using var db = TestDb.Create();
        var svc = new PayrollService(db);

        var s = await svc.SaveSalaryAsync(new SalaryInput
        {
            EmpNumber = 2, SalaryComponent = "Basic", CurrencyId = "IDR", PayPeriodCode = "4", Amount = 15_000_000.5m,
        });

        Assert.Equal("15000000.50", s.BasicSalary);
        Assert.Equal(15_000_000.5m, IPayrollService.ParseAmount(s.BasicSalary));
        Assert.Null(IPayrollService.ParseAmount("def502004a..."));
    }

    [Fact]
    public async Task SaveSalary_InvalidCurrency_Throws()
    {
        await using var db = TestDb.Create();
        var svc = new PayrollService(db);
        await Assert.ThrowsAsync<BusinessRuleException>(() => svc.SaveSalaryAsync(new SalaryInput
        {
            EmpNumber = 2, SalaryComponent = "Basic", CurrencyId = "XXX", Amount = 1,
        }));
    }
}

public class AttendanceServiceTests
{
    [Fact]
    public async Task PunchIn_Twice_Throws_ThenPunchOut()
    {
        await using var db = TestDb.Create();
        var svc = new AttendanceService(db);

        var rec = await svc.PunchInAsync(2, "WFO");
        Assert.Equal(AttendanceRecord.StatePunchedIn, rec.State);
        Assert.NotNull(rec.PunchInTimezoneName);

        await Assert.ThrowsAsync<BusinessRuleException>(() => svc.PunchInAsync(2, null));

        var outRec = await svc.PunchOutAsync(2, "pulang");
        Assert.Equal(AttendanceRecord.StatePunchedOut, outRec.State);
        await Assert.ThrowsAsync<BusinessRuleException>(() => svc.PunchOutAsync(2, null));
    }
}

public class EmployeeServiceTests
{
    [Fact]
    public async Task Create_GeneratesNextEmployeeId_AndRejectsDuplicate()
    {
        await using var db = TestDb.Create();
        var svc = new EmployeeService(db);

        var e = await svc.CreateAsync(new Employee { FirstName = "Siti", LastName = "Aminah" });
        Assert.Equal("0003", e.EmployeeId);

        await Assert.ThrowsAsync<BusinessRuleException>(() =>
            svc.CreateAsync(new Employee { FirstName = "X", LastName = "Y", EmployeeId = "0001" }));
    }
}
