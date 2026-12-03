using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.DependencyInjection;
using OrangeHRM.Core.Security;
using OrangeHRM.Core.Services;
using OrangeHRM.Data;

namespace OrangeHRM.Core;

public static class ServiceCollectionExtensions
{
    /// <summary>Daftarkan DbContext + seluruh service bisnis OrangeHRM.</summary>
    public static IServiceCollection AddOrangeHrmCore(this IServiceCollection services, string connectionString)
    {
        services.AddSingleton<Auditing.AuditState>();
        services.AddSingleton<Auditing.AuditInterceptor>();
        services.AddOrangeHrmData(connectionString, (sp, opt) => opt.AddInterceptors(sp.GetRequiredService<Auditing.AuditInterceptor>()));
        services.AddMemoryCache();

        // Hak akses berbasis ohrm_user_role_screen / ohrm_user_role_data_group
        services.AddScoped<IPermissionService, PermissionService>();
        services.AddSingleton<IAuthorizationPolicyProvider, ScreenPolicyProvider>();
        services.AddScoped<IAuthorizationHandler, ScreenAuthorizationHandler>();
        services.AddHttpContextAccessor();
        services.AddScoped<UserAccess>();

        services.AddScoped<IAuthService, AuthService>();
        services.AddScoped<IEmployeeService, EmployeeService>();
        services.AddScoped<IAdminService, AdminService>();
        services.AddScoped<ILeaveService, LeaveService>();
        services.AddScoped<IAttendanceService, AttendanceService>();
        services.AddScoped<IAttendanceConfigService, AttendanceConfigService>();
        services.AddScoped<IPerformanceService, PerformanceService>();
        services.AddScoped<IPerformanceTrackerService, PerformanceTrackerService>();
        services.AddScoped<IRecruitmentService, RecruitmentService>();
        services.AddScoped<IClaimService, ClaimService>();
        services.AddScoped<IDirectoryService, DirectoryService>();
        services.AddScoped<IBuzzService, BuzzService>();
        services.AddScoped<IMaintenanceService, MaintenanceService>();
        services.AddScoped<IDashboardWidgets, DashboardWidgets>();
        services.AddScoped<ITranslationService, TranslationService>();
        services.AddScoped<IAuditLogService, AuditLogService>();
        services.AddScoped<IPayrollService, PayrollService>();
        services.AddScoped<IDashboardService, DashboardService>();
        services.AddScoped<IUserService, UserService>();

        // Master data Admin
        services.AddScoped(typeof(ILookupService<>), typeof(LookupService<>));
        services.AddScoped<IPayGradeService, PayGradeService>();
        services.AddScoped<IWorkShiftService, WorkShiftService>();
        services.AddScoped<IOrganizationService, OrganizationService>();
        services.AddScoped<IConfigService, ConfigService>();
        services.AddScoped<ISettingsService, SettingsService>();
        services.AddScoped<IEmailSender, SmtpEmailSender>();
        services.AddScoped<INotificationService, NotificationService>();
        services.AddScoped<IMailQueueProcessor, MailQueueProcessor>();
        services.AddScoped<AppFormat>();
        services.AddScoped<IEmployeeProfileService, EmployeeProfileService>();
        services.AddScoped<IEmployeeFileService, EmployeeFileService>();
        services.AddScoped<ICustomFieldService, CustomFieldService>();
        services.AddScoped<IEmployeeImportService, EmployeeImportService>();
        services.AddScoped<ILeavePeriodService, LeavePeriodService>();
        services.AddScoped<ILeaveEntitlementService, LeaveEntitlementService>();
        services.AddScoped<ILeaveConfigService, LeaveConfigService>();
        services.AddScoped<IPimReportService, PimReportService>();
        services.AddScoped<ILeaveReportService, LeaveReportService>();
        services.AddScoped<ITimeProjectService, TimeProjectService>();
        services.AddScoped<ITimesheetService, TimesheetService>();
        services.AddScoped<ITimeReportService, TimeReportService>();
        return services;
    }

    /// <summary>Pengirim email antrian (ohrm_mail_queue) di background. Daftarkan hanya di satu aplikasi (Web).</summary>
    public static IServiceCollection AddOrangeHrmMailQueueWorker(this IServiceCollection services) =>
        services.AddHostedService<MailQueueWorker>();
}
