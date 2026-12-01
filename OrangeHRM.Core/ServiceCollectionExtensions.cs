using Microsoft.Extensions.DependencyInjection;
using OrangeHRM.Core.Services;
using OrangeHRM.Data;

namespace OrangeHRM.Core;

public static class ServiceCollectionExtensions
{
    /// <summary>Daftarkan DbContext + seluruh service bisnis OrangeHRM.</summary>
    public static IServiceCollection AddOrangeHrmCore(this IServiceCollection services, string connectionString)
    {
        services.AddOrangeHrmData(connectionString);

        services.AddScoped<IAuthService, AuthService>();
        services.AddScoped<IEmployeeService, EmployeeService>();
        services.AddScoped<IAdminService, AdminService>();
        services.AddScoped<ILeaveService, LeaveService>();
        services.AddScoped<IAttendanceService, AttendanceService>();
        services.AddScoped<IPerformanceService, PerformanceService>();
        services.AddScoped<IRecruitmentService, RecruitmentService>();
        services.AddScoped<IPayrollService, PayrollService>();
        services.AddScoped<IDashboardService, DashboardService>();
        return services;
    }
}
