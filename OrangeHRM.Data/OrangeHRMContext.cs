using Microsoft.EntityFrameworkCore;
using OrangeHRM.Entities;

namespace OrangeHRM.Data;

/// <summary>
/// DbContext untuk database OrangeHRM hasil migrasi MySQL -> SQL Server.
/// Skema database dikelola oleh script di folder /database (bukan EF Migrations),
/// karena itu tidak ada EnsureCreated/Migrate di aplikasi.
/// </summary>
public class OrangeHRMContext : DbContext
{
    /// <summary>Schema SQL Server tempat tabel OrangeHRM berada.</summary>
    public const string Schema = "orangehrm_db";

    public OrangeHRMContext(DbContextOptions<OrangeHRMContext> options) : base(options) { }

    public DbSet<Employee> Employees => Set<Employee>();
    public DbSet<User> Users => Set<User>();
    // ---- PIM detail ----
    public DbSet<EmergencyContact> EmergencyContacts => Set<EmergencyContact>();
    public DbSet<Dependent> Dependents => Set<Dependent>();
    public DbSet<ImmigrationRecord> ImmigrationRecords => Set<ImmigrationRecord>();
    public DbSet<WorkExperience> WorkExperiences => Set<WorkExperience>();
    public DbSet<EmpEducation> EmpEducations => Set<EmpEducation>();
    public DbSet<EmpSkill> EmpSkills => Set<EmpSkill>();
    public DbSet<EmpLanguage> EmpLanguages => Set<EmpLanguage>();
    public DbSet<EmpLicense> EmpLicenses => Set<EmpLicense>();
    public DbSet<EmpMembership> EmpMemberships => Set<EmpMembership>();
    public DbSet<EmpContract> EmpContracts => Set<EmpContract>();
    public DbSet<EmpTermination> EmpTerminations => Set<EmpTermination>();
    public DbSet<TerminationReason> TerminationReasons => Set<TerminationReason>();
    public DbSet<ReportingMethod> ReportingMethods => Set<ReportingMethod>();
    public DbSet<EmpAttachment> EmpAttachments => Set<EmpAttachment>();
    public DbSet<EmpPicture> EmpPictures => Set<EmpPicture>();
    public DbSet<CustomField> CustomFields => Set<CustomField>();
    public DbSet<Report> Reports => Set<Report>();
    public DbSet<Customer> Customers => Set<Customer>();
    public DbSet<Project> Projects => Set<Project>();
    public DbSet<ProjectActivity> ProjectActivities => Set<ProjectActivity>();
    public DbSet<Timesheet> Timesheets => Set<Timesheet>();
    public DbSet<TimesheetItem> TimesheetItems => Set<TimesheetItem>();
    public DbSet<TimesheetActionLog> TimesheetActionLogs => Set<TimesheetActionLog>();
    public DbSet<SelectedDisplayField> SelectedDisplayFields => Set<SelectedDisplayField>();
    public DbSet<SelectedDisplayFieldGroup> SelectedDisplayFieldGroups => Set<SelectedDisplayFieldGroup>();
    public DbSet<SelectedFilterField> SelectedFilterFields => Set<SelectedFilterField>();
    public DbSet<UserRole> UserRoles => Set<UserRole>();
    public DbSet<ConfigEntry> Config => Set<ConfigEntry>();
    public DbSet<OrganizationInfo> OrganizationInfos => Set<OrganizationInfo>();
    public DbSet<EmailConfiguration> EmailConfigurations => Set<EmailConfiguration>();
    public DbSet<EmailNotification> EmailNotifications => Set<EmailNotification>();
    public DbSet<EmailSubscriber> EmailSubscribers => Set<EmailSubscriber>();
    public DbSet<MailQueueItem> MailQueue => Set<MailQueueItem>();
    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();
    public DbSet<I18nLanguage> I18nLanguages => Set<I18nLanguage>();
    public DbSet<I18nGroup> I18nGroups => Set<I18nGroup>();
    public DbSet<I18nLangString> I18nLangStrings => Set<I18nLangString>();
    public DbSet<I18nTranslate> I18nTranslates => Set<I18nTranslate>();
    public DbSet<Module> Modules => Set<Module>();
    public DbSet<Screen> Screens => Set<Screen>();
    public DbSet<UserRoleScreen> UserRoleScreens => Set<UserRoleScreen>();
    public DbSet<DataGroup> DataGroups => Set<DataGroup>();
    public DbSet<UserRoleDataGroup> UserRoleDataGroups => Set<UserRoleDataGroup>();
    public DbSet<EmpReportTo> EmpReportTos => Set<EmpReportTo>();
    public DbSet<JobInterviewInterviewer> JobInterviewInterviewers => Set<JobInterviewInterviewer>();
    public DbSet<ProjectAdmin> ProjectAdmins => Set<ProjectAdmin>();
    public DbSet<PerformanceTrackerReviewer> PerformanceTrackerReviewers => Set<PerformanceTrackerReviewer>();

    public DbSet<JobTitle> JobTitles => Set<JobTitle>();
    public DbSet<Subunit> Subunits => Set<Subunit>();
    public DbSet<Location> Locations => Set<Location>();
    public DbSet<WorkWeek> WorkWeeks => Set<WorkWeek>();
    public DbSet<EmploymentStatus> EmploymentStatuses => Set<EmploymentStatus>();
    public DbSet<JobCategory> JobCategories => Set<JobCategory>();
    public DbSet<Nationality> Nationalities => Set<Nationality>();
    public DbSet<Skill> Skills => Set<Skill>();
    public DbSet<Education> Educations => Set<Education>();
    public DbSet<License> Licenses => Set<License>();
    public DbSet<Language> Languages => Set<Language>();
    public DbSet<Membership> Memberships => Set<Membership>();
    public DbSet<PayGrade> PayGrades => Set<PayGrade>();
    public DbSet<PayGradeCurrency> PayGradeCurrencies => Set<PayGradeCurrency>();
    public DbSet<WorkShift> WorkShifts => Set<WorkShift>();
    public DbSet<Country> Countries => Set<Country>();
    public DbSet<Province> Provinces => Set<Province>();
    public DbSet<EmpLocation> EmpLocations => Set<EmpLocation>();
    public DbSet<Holiday> Holidays => Set<Holiday>();

    public DbSet<LeaveType> LeaveTypes => Set<LeaveType>();
    public DbSet<LeaveRequest> LeaveRequests => Set<LeaveRequest>();
    public DbSet<Leave> Leaves => Set<Leave>();
    public DbSet<LeaveRequestComment> LeaveRequestComments => Set<LeaveRequestComment>();
    public DbSet<LeaveStatus> LeaveStatuses => Set<LeaveStatus>();
    public DbSet<LeaveEntitlement> LeaveEntitlements => Set<LeaveEntitlement>();
    public DbSet<LeaveLeaveEntitlement> LeaveLeaveEntitlements => Set<LeaveLeaveEntitlement>();
    public DbSet<LeavePeriodHistory> LeavePeriodHistories => Set<LeavePeriodHistory>();
    public DbSet<LeaveComment> LeaveComments => Set<LeaveComment>();

    public DbSet<AttendanceRecord> AttendanceRecords => Set<AttendanceRecord>();
    public DbSet<WorkflowStateMachine> WorkflowStateMachines => Set<WorkflowStateMachine>();

    public DbSet<Kpi> Kpis => Set<Kpi>();
    public DbSet<PerformanceReview> PerformanceReviews => Set<PerformanceReview>();
    public DbSet<Reviewer> Reviewers => Set<Reviewer>();
    public DbSet<ReviewerRating> ReviewerRatings => Set<ReviewerRating>();
    public DbSet<PerformanceTracker> PerformanceTrackers => Set<PerformanceTracker>();
    public DbSet<PerformanceTrackerLog> PerformanceTrackerLogs => Set<PerformanceTrackerLog>();

    public DbSet<JobVacancy> JobVacancies => Set<JobVacancy>();
    public DbSet<JobCandidate> JobCandidates => Set<JobCandidate>();
    public DbSet<JobCandidateVacancy> JobCandidateVacancies => Set<JobCandidateVacancy>();
    public DbSet<JobCandidateHistory> JobCandidateHistories => Set<JobCandidateHistory>();
    public DbSet<JobCandidateAttachment> JobCandidateAttachments => Set<JobCandidateAttachment>();
    public DbSet<JobInterview> JobInterviews => Set<JobInterview>();
    public DbSet<ClaimEvent> ClaimEvents => Set<ClaimEvent>();
    public DbSet<ExpenseType> ExpenseTypes => Set<ExpenseType>();
    public DbSet<ClaimRequest> ClaimRequests => Set<ClaimRequest>();
    public DbSet<ClaimExpense> ClaimExpenses => Set<ClaimExpense>();
    public DbSet<ClaimAttachment> ClaimAttachments => Set<ClaimAttachment>();
    public DbSet<BuzzPost> BuzzPosts => Set<BuzzPost>();
    public DbSet<BuzzShare> BuzzShares => Set<BuzzShare>();
    public DbSet<BuzzComment> BuzzComments => Set<BuzzComment>();
    public DbSet<BuzzLikeOnShare> BuzzLikesOnShare => Set<BuzzLikeOnShare>();
    public DbSet<BuzzLikeOnComment> BuzzLikesOnComment => Set<BuzzLikeOnComment>();
    public DbSet<BuzzPhoto> BuzzPhotos => Set<BuzzPhoto>();

    public DbSet<PayPeriod> PayPeriods => Set<PayPeriod>();
    public DbSet<CurrencyType> CurrencyTypes => Set<CurrencyType>();
    public DbSet<EmpBasicSalary> EmpBasicSalaries => Set<EmpBasicSalary>();
    public DbSet<EmpDirectDebit> EmpDirectDebits => Set<EmpDirectDebit>();

    protected override void OnModelCreating(ModelBuilder b)
    {
        base.OnModelCreating(b);
        b.HasDefaultSchema(Schema);

        // Relasi didefinisikan eksplisit; constraint FK sebenarnya sudah ada di DB.
        // DeleteBehavior.ClientSetNull/Restrict: aplikasi tidak pernah mengandalkan cascade dari EF.
        b.Entity<Employee>(e =>
        {
            e.HasOne(x => x.JobTitle).WithMany().HasForeignKey(x => x.JobTitleId).OnDelete(DeleteBehavior.ClientSetNull);
            e.HasOne(x => x.Subunit).WithMany().HasForeignKey(x => x.SubunitId).OnDelete(DeleteBehavior.ClientSetNull);
            e.HasOne(x => x.EmploymentStatus).WithMany().HasForeignKey(x => x.EmploymentStatusId).OnDelete(DeleteBehavior.ClientSetNull);
            e.HasOne(x => x.Nationality).WithMany().HasForeignKey(x => x.NationalityId).OnDelete(DeleteBehavior.ClientSetNull);
            e.HasOne(x => x.Termination).WithMany().HasForeignKey(x => x.TerminationId).OnDelete(DeleteBehavior.ClientSetNull);
        });

        // ---- PIM detail ----
        b.Entity<EmergencyContact>().HasKey(x => new { x.EmpNumber, x.SeqNo });
        b.Entity<Dependent>().HasKey(x => new { x.EmpNumber, x.SeqNo });
        b.Entity<ImmigrationRecord>().HasKey(x => new { x.EmpNumber, x.SeqNo });
        b.Entity<WorkExperience>().HasKey(x => new { x.EmpNumber, x.SeqNo });
        b.Entity<EmpContract>().HasKey(x => new { x.EmpNumber, x.SeqNo });
        b.Entity<EmpSkill>(e =>
        {
            e.HasKey(x => new { x.EmpNumber, x.SkillId });
            e.HasOne(x => x.Skill).WithMany().HasForeignKey(x => x.SkillId).OnDelete(DeleteBehavior.Cascade);
        });
        b.Entity<EmpLanguage>(e =>
        {
            e.HasKey(x => new { x.EmpNumber, x.LanguageId, x.Fluency });
            e.HasOne(x => x.Language).WithMany().HasForeignKey(x => x.LanguageId).OnDelete(DeleteBehavior.Cascade);
        });
        b.Entity<EmpLicense>(e =>
        {
            e.HasKey(x => new { x.EmpNumber, x.LicenseId });
            e.HasOne(x => x.License).WithMany().HasForeignKey(x => x.LicenseId).OnDelete(DeleteBehavior.Cascade);
        });
        b.Entity<EmpEducation>().HasOne(x => x.Education).WithMany().HasForeignKey(x => x.EducationId).OnDelete(DeleteBehavior.Cascade);
        b.Entity<EmpMembership>().HasOne(x => x.Membership).WithMany().HasForeignKey(x => x.MembershipId).OnDelete(DeleteBehavior.Cascade);
        b.Entity<EmpTermination>().HasOne(x => x.Reason).WithMany().HasForeignKey(x => x.ReasonId).OnDelete(DeleteBehavior.ClientSetNull);
        b.Entity<TerminationReason>().Property(x => x.Name).IsRequired(false);
        b.Entity<EmpAttachment>().HasKey(x => new { x.EmpNumber, x.AttachId });
        b.Entity<Report>(e =>
        {
            e.HasMany(x => x.DisplayFields).WithOne().HasForeignKey(x => x.ReportId).OnDelete(DeleteBehavior.Cascade);
            e.HasMany(x => x.DisplayFieldGroups).WithOne().HasForeignKey(x => x.ReportId).OnDelete(DeleteBehavior.Cascade);
            e.HasMany(x => x.FilterFields).WithOne().HasForeignKey(x => x.ReportId).OnDelete(DeleteBehavior.Cascade);
        });
        b.Entity<SelectedFilterField>().HasKey(x => new { x.ReportId, x.FilterFieldId });
        b.Entity<EmpAttachment>().Property(x => x.AttachId).ValueGeneratedNever();

        b.Entity<User>(e =>
        {
            e.HasOne(x => x.UserRole).WithMany().HasForeignKey(x => x.UserRoleId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Employee).WithMany().HasForeignKey(x => x.EmpNumber).OnDelete(DeleteBehavior.ClientSetNull);
        });

        // ---- Security / role ----
        b.Entity<Screen>().HasOne(x => x.Module).WithMany().HasForeignKey(x => x.ModuleId).OnDelete(DeleteBehavior.Restrict);
        b.Entity<UserRoleScreen>(e =>
        {
            e.HasOne(x => x.UserRole).WithMany().HasForeignKey(x => x.UserRoleId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Screen).WithMany().HasForeignKey(x => x.ScreenId).OnDelete(DeleteBehavior.Restrict);
        });
        b.Entity<UserRoleDataGroup>(e =>
        {
            e.HasOne(x => x.UserRole).WithMany().HasForeignKey(x => x.UserRoleId).OnDelete(DeleteBehavior.ClientSetNull);
            e.HasOne(x => x.DataGroup).WithMany().HasForeignKey(x => x.DataGroupId).OnDelete(DeleteBehavior.ClientSetNull);
        });
        // Tabel relasi tanpa PK tunggal -> composite key
        b.Entity<EmpReportTo>().HasKey(x => new { x.SupervisorEmpNumber, x.SubordinateEmpNumber, x.ReportingMode });
        b.Entity<JobInterviewInterviewer>().HasKey(x => new { x.InterviewId, x.InterviewerEmpNumber });
        b.Entity<ProjectAdmin>().HasKey(x => new { x.ProjectId, x.EmpNumber });
        b.Entity<ProjectAdmin>().HasOne(x => x.Employee).WithMany().HasForeignKey(x => x.EmpNumber).OnDelete(DeleteBehavior.Cascade);
        b.Entity<Timesheet>(e =>
        {
            e.HasMany(x => x.Items).WithOne().HasForeignKey(x => x.TimesheetId).OnDelete(DeleteBehavior.Cascade);
            e.HasMany(x => x.Actions).WithOne().HasForeignKey(x => x.TimesheetId).OnDelete(DeleteBehavior.Cascade);
        });
        b.Entity<Project>(e =>
        {
            e.HasOne(x => x.Customer).WithMany().HasForeignKey(x => x.CustomerId).OnDelete(DeleteBehavior.Restrict);
            e.HasMany(x => x.Activities).WithOne().HasForeignKey(x => x.ProjectId).OnDelete(DeleteBehavior.Cascade);
            e.HasMany(x => x.Admins).WithOne().HasForeignKey(x => x.ProjectId).OnDelete(DeleteBehavior.Cascade);
        });

        // ---- Master data ----
        b.Entity<PayGradeCurrency>(e =>
        {
            e.HasKey(x => new { x.PayGradeId, x.CurrencyId });
            e.HasOne(x => x.Currency).WithMany().HasForeignKey(x => x.CurrencyId).OnDelete(DeleteBehavior.Restrict);
        });
        b.Entity<PayGrade>()
            .HasMany(x => x.Currencies).WithOne().HasForeignKey(x => x.PayGradeId).OnDelete(DeleteBehavior.Cascade);
        b.Entity<EmailNotification>()
            .HasMany(x => x.Subscribers).WithOne().HasForeignKey(x => x.NotificationId).OnDelete(DeleteBehavior.Cascade);
        b.Entity<EmpLocation>().HasKey(x => new { x.EmpNumber, x.LocationId });
        // Kolom name nullable di DB (warisan MySQL); validasi wajib-isi dilakukan di service.
        b.Entity<JobCategory>().Property(x => x.Name).IsRequired(false);
        b.Entity<Language>().Property(x => x.Name).IsRequired(false);
        b.Entity<PayGrade>().Property(x => x.Name).IsRequired(false);
        b.Entity<Skill>().Property(x => x.Name).IsRequired(false);

        b.Entity<LeaveRequest>(e =>
        {
            e.HasOne(x => x.LeaveType).WithMany().HasForeignKey(x => x.LeaveTypeId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Employee).WithMany().HasForeignKey(x => x.EmpNumber).OnDelete(DeleteBehavior.Restrict);
            e.HasMany(x => x.Leaves).WithOne(x => x.LeaveRequest).HasForeignKey(x => x.LeaveRequestId).OnDelete(DeleteBehavior.Restrict);
            e.HasMany(x => x.Comments).WithOne().HasForeignKey(x => x.LeaveRequestId).OnDelete(DeleteBehavior.Restrict);
        });

        b.Entity<LeaveLeaveEntitlement>(e =>
        {
            e.HasOne(x => x.Leave).WithMany().HasForeignKey(x => x.LeaveId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(x => x.Entitlement).WithMany().HasForeignKey(x => x.EntitlementId).OnDelete(DeleteBehavior.Cascade);
        });
        b.Entity<LeaveEntitlement>(e =>
        {
            e.HasOne(x => x.LeaveType).WithMany().HasForeignKey(x => x.LeaveTypeId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Employee).WithMany().HasForeignKey(x => x.EmpNumber).OnDelete(DeleteBehavior.Restrict);
        });

        b.Entity<Kpi>()
            .HasOne(x => x.JobTitle).WithMany().HasForeignKey(x => x.JobTitleId).OnDelete(DeleteBehavior.Restrict);

        b.Entity<PerformanceReview>(e =>
        {
            e.HasOne(x => x.Employee).WithMany().HasForeignKey(x => x.EmpNumber).OnDelete(DeleteBehavior.ClientSetNull);
            e.HasOne(x => x.JobTitle).WithMany().HasForeignKey(x => x.JobTitleId).OnDelete(DeleteBehavior.ClientSetNull);
        });

        b.Entity<JobVacancy>(e =>
        {
            e.HasOne(x => x.JobTitle).WithMany().HasForeignKey(x => x.JobTitleId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.HiringManager).WithMany().HasForeignKey(x => x.HiringManagerId).OnDelete(DeleteBehavior.ClientSetNull);
        });

        // Recruitment: relasi tanpa navigasi agar EF mengurutkan DELETE sesuai FK (history/interview -> candidate)
        b.Entity<JobCandidateVacancy>().HasOne<JobCandidate>().WithMany().HasForeignKey(x => x.CandidateId).OnDelete(DeleteBehavior.Cascade);
        b.Entity<JobCandidateVacancy>().HasOne<JobVacancy>().WithMany().HasForeignKey(x => x.VacancyId).OnDelete(DeleteBehavior.NoAction);
        b.Entity<JobCandidateHistory>().HasOne<JobCandidate>().WithMany().HasForeignKey(x => x.CandidateId).OnDelete(DeleteBehavior.NoAction);
        b.Entity<JobCandidateHistory>().HasOne<JobInterview>().WithMany().HasForeignKey(x => x.InterviewId).OnDelete(DeleteBehavior.NoAction);
        b.Entity<JobCandidateAttachment>().HasOne<JobCandidate>().WithMany().HasForeignKey(x => x.CandidateId).OnDelete(DeleteBehavior.Cascade);
        b.Entity<JobInterview>().HasOne<JobCandidate>().WithMany().HasForeignKey(x => x.CandidateId).OnDelete(DeleteBehavior.Cascade);
        b.Entity<JobInterview>().HasOne<JobCandidateVacancy>().WithMany().HasForeignKey(x => x.CandidateVacancyId).OnDelete(DeleteBehavior.NoAction);
        b.Entity<JobInterviewInterviewer>().HasOne<JobInterview>().WithMany().HasForeignKey(x => x.InterviewId).OnDelete(DeleteBehavior.NoAction);

        // Buzz: relasi tanpa navigasi agar urutan DELETE mengikuti FK
        b.Entity<BuzzShare>().HasOne<BuzzPost>().WithMany().HasForeignKey(x => x.PostId).OnDelete(DeleteBehavior.NoAction);
        b.Entity<BuzzPhoto>().HasOne<BuzzPost>().WithMany().HasForeignKey(x => x.PostId).OnDelete(DeleteBehavior.Cascade);
        b.Entity<BuzzComment>().HasOne<BuzzShare>().WithMany().HasForeignKey(x => x.ShareId).OnDelete(DeleteBehavior.NoAction);
        b.Entity<BuzzLikeOnShare>().HasOne<BuzzShare>().WithMany().HasForeignKey(x => x.ShareId).OnDelete(DeleteBehavior.NoAction);
        b.Entity<BuzzLikeOnComment>().HasOne<BuzzComment>().WithMany().HasForeignKey(x => x.CommentId).OnDelete(DeleteBehavior.NoAction);

        b.Entity<ClaimAttachment>().HasKey(x => new { x.RequestId, x.AttachId });
        b.Entity<ClaimAttachment>().Property(x => x.AttachId).ValueGeneratedNever();

        b.Entity<EmpBasicSalary>(e =>
        {
            e.HasOne(x => x.Employee).WithMany().HasForeignKey(x => x.EmpNumber).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.PayPeriod).WithMany().HasForeignKey(x => x.PayPeriodCode).OnDelete(DeleteBehavior.ClientSetNull);
            e.HasOne(x => x.Currency).WithMany().HasForeignKey(x => x.CurrencyId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.DirectDebit).WithOne().HasForeignKey<EmpDirectDebit>(x => x.SalaryId).OnDelete(DeleteBehavior.Cascade);
        });
    }
}
