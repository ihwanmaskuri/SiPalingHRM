using Microsoft.AspNetCore.Mvc;
using OrangeHRM.Core.Security;
using OrangeHRM.Core.Services;
using OrangeHRM.Entities;

namespace OrangeHRM.Web.ViewComponents;

public class PimExtrasModel
{
    public int EmpNumber { get; init; }
    public PimSection Section { get; init; } = null!;
    public List<AttachmentInfo> Attachments { get; init; } = new();
    public List<CustomField> CustomFields { get; init; } = new();
    public Dictionary<int, string?> CustomValues { get; init; } = new();
    public CrudPermission AttachmentPerm { get; init; }
    public CrudPermission CustomPerm { get; init; }
}

/// <summary>
/// Bagian "Custom Fields" dan "Attachments" di bawah setiap tab PIM.
/// Pemakaian: @await Component.InvokeAsync("PimExtras", new { section = "contact", empNumber = 5 })
/// </summary>
public class PimExtrasViewComponent(IEmployeeFileService files, ICustomFieldService customFields, UserAccess access) : ViewComponent
{
    public async Task<IViewComponentResult> InvokeAsync(string section, int empNumber)
    {
        var s = PimSections.Find(section);
        if (s is null || (empNumber != access.EmpNumber && !await access.ManagesAsync(empNumber)))
            return Content(string.Empty);

        var attPerm = await access.DataGroupAsync(s.AttachmentDataGroup, empNumber);
        var cfPerm = await access.DataGroupAsync(s.CustomFieldDataGroup, empNumber);
        var fields = cfPerm.Read ? await customFields.GetByScreenAsync(s.Key) : new List<CustomField>();

        var model = new PimExtrasModel
        {
            EmpNumber = empNumber,
            Section = s,
            Attachments = attPerm.Read ? await files.GetAttachmentsAsync(empNumber, s.Key) : new List<AttachmentInfo>(),
            CustomFields = fields,
            CustomValues = fields.Count > 0 ? await customFields.GetValuesAsync(empNumber, s.Key) : new Dictionary<int, string?>(),
            AttachmentPerm = attPerm,
            CustomPerm = cfPerm,
        };
        return View(model);
    }
}
