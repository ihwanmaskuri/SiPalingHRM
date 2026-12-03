namespace OrangeHRM.Core.Services;

/// <summary>
/// Bagian (tab) PIM beserta screen &amp; data group OrangeHRM-nya. Key = nilai kolom "screen"
/// di hs_hr_emp_attachment / hs_hr_custom_fields.
/// </summary>
public sealed record PimSection(string Key, string Title, string Screen, string DataGroup)
{
    public string AttachmentDataGroup => Key + "_attachment";
    public string CustomFieldDataGroup => Key + "_custom_fields";
}

public static class PimSections
{
    public static readonly IReadOnlyList<PimSection> All = new[]
    {
        new PimSection("personal", "Personal Details", "viewPersonalDetails", "personal_information"),
        new PimSection("contact", "Contact Details", "contactDetails", "contact_details"),
        new PimSection("emergency", "Emergency Contacts", "viewEmergencyContacts", "emergency_contacts"),
        new PimSection("dependents", "Dependents", "viewDependents", "dependents"),
        new PimSection("immigration", "Immigration", "viewImmigration", "immigration"),
        new PimSection("job", "Job", "viewJobDetails", "job_details"),
        new PimSection("salary", "Salary", "viewSalaryList", "salary_details"),
        new PimSection("report-to", "Report-to", "viewReportToDetails", "supervisor"),
        new PimSection("qualifications", "Qualifications", "viewQualifications", "qualification_work"),
        new PimSection("membership", "Memberships", "viewMemberships", "membership"),
    };

    public static PimSection? Find(string? key) =>
        All.FirstOrDefault(s => string.Equals(s.Key, key, StringComparison.OrdinalIgnoreCase));
}
