using Microsoft.Extensions.DependencyInjection;
using OrangeHRM.Entities;

namespace OrangeHRM.Core.Services;

/// <summary>
/// Daftar master data sederhana yang dikelola lewat satu halaman generik (/Lookup/{kind}).
/// ViewUrl/SaveUrl/DeleteUrl = ohrm_screen.action_url untuk cek hak akses.
/// </summary>
public sealed record LookupKind(
    string Key,
    string Title,
    string Group,
    Type EntityType,
    string ViewUrl,
    string SaveUrl,
    string? DeleteUrl,
    bool HasDescription = false,
    string? DetailController = null);

public static class LookupRegistry
{
    public static readonly IReadOnlyList<LookupKind> All = new[]
    {
        new LookupKind("pay-grade", "Pay Grades", "Job", typeof(PayGrade), "viewPayGrades", "payGrade", "deletePayGrades", DetailController: "PayGrade"),
        new LookupKind("employment-status", "Employment Status", "Job", typeof(EmploymentStatus), "employmentStatus", "saveEmploymentStatus", null),
        new LookupKind("job-category", "Job Categories", "Job", typeof(JobCategory), "jobCategory", "saveJobCategory", null),
        new LookupKind("skill", "Skills", "Qualifications", typeof(Skill), "viewSkills", "saveSkills", null, HasDescription: true),
        new LookupKind("education", "Education", "Qualifications", typeof(Education), "viewEducation", "saveEducation", null),
        new LookupKind("license", "Licenses", "Qualifications", typeof(License), "viewLicenses", "saveLicenses", null),
        new LookupKind("language", "Languages", "Qualifications", typeof(Language), "viewLanguages", "saveLanguages", null),
        new LookupKind("membership", "Memberships", "Qualifications", typeof(Membership), "membership", "saveMemberships", null),
        new LookupKind("nationality", "Nationalities", "Nationalities", typeof(Nationality), "nationality", "saveNationality", null),
        new LookupKind("termination-reason", "Termination Reasons", "PIM", typeof(TerminationReason), "viewTerminationReasons", "saveTerminationReasons", null),
        new LookupKind("reporting-method", "Reporting Methods", "PIM", typeof(ReportingMethod), "viewReportingMethods", "saveReportingMethod", null),
    };

    public static LookupKind? Find(string? key) =>
        All.FirstOrDefault(k => string.Equals(k.Key, key, StringComparison.OrdinalIgnoreCase));

    /// <summary>Adapter non-generik di atas <see cref="ILookupService{T}"/> untuk tipe entity yang dipilih saat runtime.</summary>
    public static ILookupAdapter CreateAdapter(IServiceProvider services, LookupKind kind) =>
        (ILookupAdapter)ActivatorUtilities.CreateInstance(services, typeof(LookupAdapter<>).MakeGenericType(kind.EntityType));
}

public interface ILookupAdapter
{
    Task<List<INamedLookup>> GetAllAsync(CancellationToken ct);
    Task SaveAsync(int id, string name, string? description, CancellationToken ct);
    Task<bool> DeleteAsync(int id, CancellationToken ct);
}

public sealed class LookupAdapter<T>(ILookupService<T> service) : ILookupAdapter where T : class, INamedLookup, new()
{
    public async Task<List<INamedLookup>> GetAllAsync(CancellationToken ct) => (await service.GetAllAsync(ct)).Cast<INamedLookup>().ToList();
    public Task SaveAsync(int id, string name, string? description, CancellationToken ct) => service.SaveAsync(id, name, description, ct);
    public Task<bool> DeleteAsync(int id, CancellationToken ct) => service.DeleteAsync(id, ct);
}
