using Microsoft.EntityFrameworkCore;
using OrangeHRM.Data;
using OrangeHRM.Entities;

namespace OrangeHRM.Tests;

internal static class TestDb
{
    /// <summary>DbContext InMemory baru dengan data dasar (1 employee, 1 leave type, work week Sabtu/Minggu libur).</summary>
    public static OrangeHRMContext Create(params Microsoft.EntityFrameworkCore.Diagnostics.IInterceptor[] interceptors)
    {
        var options = new DbContextOptionsBuilder<OrangeHRMContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .AddInterceptors(interceptors)
            .Options;
        var db = new OrangeHRMContext(options);

        db.Employees.Add(new Employee { EmpNumber = 1, EmployeeId = "0001", FirstName = "OrangeHRM", LastName = "Admin" });
        db.Employees.Add(new Employee { EmpNumber = 2, EmployeeId = "0002", FirstName = "Budi", LastName = "Santoso" });
        db.LeaveTypes.Add(new LeaveType { Id = 1, Name = "Annual Leave" });
        db.WorkWeeks.Add(new WorkWeek { Id = 1, Sat = 8, Sun = 8 });
        // Jatah cuti Annual Leave 2026 untuk employee 2 (dibutuhkan ApplyAsync)
        db.LeaveEntitlements.Add(new LeaveEntitlement
        {
            Id = 1, EmpNumber = 2, LeaveTypeId = 1, NoOfDays = 12,
            FromDate = new DateTime(2026, 1, 1), ToDate = new DateTime(2026, 12, 31),
        });
        db.CurrencyTypes.Add(new CurrencyType { CurrencyId = "IDR", Code = 64, CurrencyName = "Indonesian Rupiah" });
        db.PayPeriods.Add(new PayPeriod { Code = "4", Name = "Monthly" });
        db.UserRoles.Add(new UserRole { Id = 1, Name = "Admin", DisplayName = "Admin" });
        db.SaveChanges();
        db.ChangeTracker.Clear();
        return db;
    }
}
