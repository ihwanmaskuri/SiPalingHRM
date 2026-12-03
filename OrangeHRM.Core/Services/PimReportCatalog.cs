using System.Globalization;
using OrangeHRM.Entities;

namespace OrangeHRM.Core.Services;

/// <summary>Data satu employee beserta tabel terkait, sebagai sumber kolom laporan PIM.</summary>
public sealed class PimReportRow
{
    public required Employee Employee { get; init; }
    public string? NationalityName { get; init; }
    public string? JobTitle { get; init; }
    public string? EmploymentStatus { get; init; }
    public string? JobCategory { get; init; }
    public string? Subunit { get; init; }
    public string? Location { get; init; }
    public string? CountryName { get; init; }
    public EmpContract? Contract { get; init; }
    public EmpTermination? Termination { get; init; }
    public string? TerminationReason { get; init; }
    public List<EmergencyContact> Emergency { get; init; } = new();
    public List<Dependent> Dependents { get; init; } = new();
    public List<ImmigrationRecord> Immigration { get; init; } = new();
    public List<SalaryItem> Salaries { get; init; } = new();
    public List<ReportToPerson> Subordinates { get; init; } = new();
    public List<ReportToPerson> Supervisors { get; init; } = new();
    public List<WorkExperience> Work { get; init; } = new();
    public List<EducationItem> Education { get; init; } = new();
    public List<NamedItem<EmpSkill>> Skills { get; init; } = new();
    public List<NamedItem<EmpLanguage>> Languages { get; init; } = new();
    public List<NamedItem<EmpLicense>> Licenses { get; init; } = new();
    public List<NamedItem<EmpMembership>> Memberships { get; init; } = new();
}

public sealed record SalaryItem(EmpBasicSalary Salary, string? PayGrade, string? PayPeriod, string? Currency, EmpDirectDebit? DirectDebit);
public sealed record ReportToPerson(string FirstName, string LastName, string Method);
public sealed record EducationItem(EmpEducation Row, string? Level);
public sealed record NamedItem<T>(T Row, string? Name);

/// <summary>Satu kolom laporan PIM (id = ohrm_display_field.display_field_id).</summary>
public sealed record PimReportField(long Id, int GroupId, string Label, Func<PimReportRow, Func<DateTime?, string>, IEnumerable<string?>> Values);

public sealed record PimReportGroup(int Id, string Name, bool IsList);

/// <summary>
/// Katalog kolom laporan PIM yang kompatibel dengan ohrm_display_field / ohrm_display_field_group OrangeHRM,
/// sehingga definisi laporan yang tersimpan di database (mis. "PIM Sample Report") bisa dijalankan.
/// </summary>
public static class PimReportCatalog
{
    public static readonly IReadOnlyList<PimReportGroup> Groups = new[]
    {
        new PimReportGroup(1, "Personal", false), new PimReportGroup(2, "Contact Details", false),
        new PimReportGroup(3, "Emergency Contacts", true), new PimReportGroup(4, "Dependents", true),
        new PimReportGroup(5, "Immigration", true), new PimReportGroup(6, "Job", false),
        new PimReportGroup(7, "Salary", true), new PimReportGroup(8, "Subordinates", true),
        new PimReportGroup(9, "Supervisors", true), new PimReportGroup(10, "Work Experience", true),
        new PimReportGroup(11, "Education", true), new PimReportGroup(12, "Skills", true),
        new PimReportGroup(13, "Languages", true), new PimReportGroup(14, "License", true),
        new PimReportGroup(15, "Memberships", true),
    };

    private static IEnumerable<string?> One(string? v) => new[] { v };
    private static string? Num(decimal? d) => d?.ToString("0.##", CultureInfo.InvariantCulture);

    private static PimReportField F(long id, int g, string label, Func<PimReportRow, string?> get) =>
        new(id, g, label, (r, _) => One(get(r)));
    private static PimReportField D(long id, int g, string label, Func<PimReportRow, DateTime?> get) =>
        new(id, g, label, (r, fmt) => One(get(r) is { } d ? fmt(d) : null));
    private static PimReportField L<T>(long id, int g, string label, Func<PimReportRow, IEnumerable<T>> items, Func<T, string?> get) =>
        new(id, g, label, (r, _) => items(r).Select(get));
    private static PimReportField LD<T>(long id, int g, string label, Func<PimReportRow, IEnumerable<T>> items, Func<T, DateTime?> get) =>
        new(id, g, label, (r, fmt) => items(r).Select(x => get(x) is { } d ? fmt(d) : null));

    public static readonly IReadOnlyList<PimReportField> Fields = new[]
    {
        // 1 Personal
        F(9, 1, "Employee Id", r => r.Employee.EmployeeId),
        F(10, 1, "Employee Last Name", r => r.Employee.LastName),
        F(11, 1, "Employee First Name", r => r.Employee.FirstName),
        F(12, 1, "Employee Middle Name", r => r.Employee.MiddleName),
        D(13, 1, "Date of Birth", r => r.Employee.Birthday),
        F(14, 1, "Nationality", r => r.NationalityName),
        F(15, 1, "Gender", r => r.Employee.Gender switch { 1 => "Male", 2 => "Female", _ => null }),
        F(17, 1, "Marital Status", r => r.Employee.MaritalStatus),
        F(18, 1, "Driver License Number", r => r.Employee.DriverLicenseNumber),
        D(19, 1, "License Expiry Date", r => r.Employee.DriverLicenseExpiry),
        F(97, 1, "Other Id", r => r.Employee.OtherId),
        // 2 Contact
        F(20, 2, "Address", r => string.Join(", ", new[] { r.Employee.Street1, r.Employee.Street2, r.Employee.City, r.Employee.Province, r.Employee.ZipCode, r.CountryName ?? r.Employee.CountryCode }
                                                  .Where(s => !string.IsNullOrWhiteSpace(s))) is { Length: > 0 } a ? a : null),
        F(21, 2, "Home Telephone", r => r.Employee.HomeTelephone),
        F(22, 2, "Mobile", r => r.Employee.Mobile),
        F(23, 2, "Work Telephone", r => r.Employee.WorkTelephone),
        F(24, 2, "Work Email", r => r.Employee.WorkEmail),
        F(25, 2, "Other Email", r => r.Employee.OtherEmail),
        // 3 Emergency contacts
        L(26, 3, "Name", r => r.Emergency, x => x.Name),
        L(27, 3, "Home Telephone", r => r.Emergency, x => x.HomePhone),
        L(28, 3, "Work Telephone", r => r.Emergency, x => x.OfficePhone),
        L(29, 3, "Relationship", r => r.Emergency, x => x.Relationship),
        L(30, 3, "Mobile", r => r.Emergency, x => x.MobilePhone),
        // 4 Dependents
        L(31, 4, "Name", r => r.Dependents, x => x.Name),
        L(32, 4, "Relationship", r => r.Dependents, x => x.RelationshipType == Dependent.Other ? x.Relationship : "Child"),
        LD(33, 4, "Date of Birth", r => r.Dependents, x => x.DateOfBirth),
        // 5 Immigration
        L(95, 5, "Document Type", r => r.Immigration, x => x.Type == 2 ? "Visa" : "Passport"),
        L(84, 5, "Number", r => r.Immigration, x => x.Number),
        LD(85, 5, "Issued Date", r => r.Immigration, x => x.IssuedDate),
        LD(86, 5, "Expiry Date", r => r.Immigration, x => x.ExpiryDate),
        L(87, 5, "Eligibility Status", r => r.Immigration, x => x.EligibleStatus),
        L(88, 5, "Issued By", r => r.Immigration, x => x.CountryCode),
        LD(89, 5, "Eligibility Review Date", r => r.Immigration, x => x.ReviewDate),
        L(90, 5, "Comments", r => r.Immigration, x => x.Comments),
        // 6 Job
        D(75, 6, "Contract Start Date", r => r.Contract?.StartDate),
        D(76, 6, "Contract End Date", r => r.Contract?.EndDate),
        F(77, 6, "Job Title", r => r.JobTitle),
        F(78, 6, "Employment Status", r => r.EmploymentStatus),
        F(80, 6, "Job Category", r => r.JobCategory),
        D(81, 6, "Joined Date", r => r.Employee.JoinedDate),
        F(82, 6, "Sub Unit", r => r.Subunit),
        F(83, 6, "Location", r => r.Location),
        D(113, 6, "Termination Date", r => r.Termination?.TerminationDate),
        F(114, 6, "Termination Reason", r => r.TerminationReason),
        F(120, 6, "Termination Note", r => r.Termination?.Note),
        // 7 Salary
        L(65, 7, "Pay Grade", r => r.Salaries, x => x.PayGrade),
        L(66, 7, "Salary Component", r => r.Salaries, x => x.Salary.SalaryComponent),
        L(67, 7, "Amount", r => r.Salaries, x => x.Salary.BasicSalary),
        L(68, 7, "Comments", r => r.Salaries, x => x.Salary.Comments),
        L(69, 7, "Pay Frequency", r => r.Salaries, x => x.PayPeriod),
        L(70, 7, "Currency", r => r.Salaries, x => x.Currency),
        L(71, 7, "Direct Deposit Account Number", r => r.Salaries, x => x.DirectDebit?.AccountNumber),
        L(72, 7, "Direct Deposit Account Type", r => r.Salaries, x => x.DirectDebit?.AccountType),
        L(73, 7, "Direct Deposit Routing Number", r => r.Salaries, x => x.DirectDebit?.RoutingNumber.ToString(CultureInfo.InvariantCulture)),
        L(74, 7, "Direct Deposit Amount", r => r.Salaries, x => Num(x.DirectDebit?.Amount)),
        // 8 Subordinates
        L(63, 8, "First Name", r => r.Subordinates, x => x.FirstName),
        L(91, 8, "Last Name", r => r.Subordinates, x => x.LastName),
        L(94, 8, "Reporting Method", r => r.Subordinates, x => x.Method),
        // 9 Supervisors
        L(62, 9, "First Name", r => r.Supervisors, x => x.FirstName),
        L(64, 9, "Last Name", r => r.Supervisors, x => x.LastName),
        L(93, 9, "Reporting Method", r => r.Supervisors, x => x.Method),
        // 10 Work experience
        L(41, 10, "Company", r => r.Work, x => x.Employer),
        L(42, 10, "Job Title", r => r.Work, x => x.JobTitle),
        LD(43, 10, "From", r => r.Work, x => x.FromDate),
        LD(44, 10, "To", r => r.Work, x => x.ToDate),
        L(45, 10, "Comment", r => r.Work, x => x.Comments),
        L(112, 10, "Duration", r => r.Work, x => x.FromDate.HasValue && x.ToDate.HasValue
            ? Math.Round((x.ToDate.Value - x.FromDate.Value).TotalDays / 365, 1).ToString("0.0", CultureInfo.InvariantCulture) : null),
        // 11 Education
        L(47, 11, "Level", r => r.Education, x => x.Level),
        L(115, 11, "Institute", r => r.Education, x => x.Row.Institute),
        L(116, 11, "Major/Specialization", r => r.Education, x => x.Row.Major),
        L(48, 11, "Year", r => r.Education, x => Num(x.Row.Year)),
        L(49, 11, "Score", r => r.Education, x => x.Row.Score),
        LD(117, 11, "Start Date", r => r.Education, x => x.Row.StartDate),
        LD(118, 11, "End Date", r => r.Education, x => x.Row.EndDate),
        // 12 Skills
        L(52, 12, "Skill", r => r.Skills, x => x.Name),
        L(53, 12, "Years of Experience", r => r.Skills, x => Num(x.Row.YearsOfExperience)),
        L(54, 12, "Comments", r => r.Skills, x => x.Row.Comments),
        // 13 Languages
        L(55, 13, "Language", r => r.Languages, x => x.Name),
        L(92, 13, "Fluency", r => r.Languages, x => EmpLanguage.Fluencies.GetValueOrDefault(x.Row.Fluency)),
        L(57, 13, "Competency", r => r.Languages, x => x.Row.Competency is short c ? EmpLanguage.Competencies.GetValueOrDefault(c) : null),
        L(58, 13, "Comments", r => r.Languages, x => x.Row.Comments),
        // 14 License
        L(59, 14, "License Type", r => r.Licenses, x => x.Name),
        L(119, 14, "License Number", r => r.Licenses, x => x.Row.LicenseNumber),
        LD(60, 14, "Issued Date", r => r.Licenses, x => x.Row.IssuedDate),
        LD(61, 14, "Expiry Date", r => r.Licenses, x => x.Row.ExpiryDate),
        // 15 Memberships
        L(35, 15, "Membership", r => r.Memberships, x => x.Name),
        L(36, 15, "Subscription Paid By", r => r.Memberships, x => x.Row.PaidBy),
        L(37, 15, "Subscription Amount", r => r.Memberships, x => Num(x.Row.Amount)),
        L(38, 15, "Currency", r => r.Memberships, x => x.Row.Currency),
        LD(39, 15, "Subscription Commence Date", r => r.Memberships, x => x.Row.CommenceDate),
        LD(40, 15, "Subscription Renewal Date", r => r.Memberships, x => x.Row.RenewalDate),
    };

    public static readonly IReadOnlyDictionary<long, PimReportField> ById = Fields.ToDictionary(f => f.Id);
}
