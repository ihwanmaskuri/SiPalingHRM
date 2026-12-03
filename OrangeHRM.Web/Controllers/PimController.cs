using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using OrangeHRM.Core;
using OrangeHRM.Core.Models;
using OrangeHRM.Core.Security;
using OrangeHRM.Core.Services;
using OrangeHRM.Entities;
using OrangeHRM.Web.Infrastructure;
using OrangeHRM.Web.Models;

namespace OrangeHRM.Web.Controllers;

/// <summary>
/// Tab profil employee (PIM): Contact, Emergency Contacts, Dependents, Immigration, Job, Report-to,
/// Qualifications, Memberships. Hak akses = screen tab + data group (self / employee yang dikelola).
/// </summary>
[Route("Pim/{empNumber:int}")]
public class PimController(IEmployeeProfileService profile, IEmployeeService employees, IAdminService admin,
    IOrganizationService org, IEmployeeFileService files, ICustomFieldService customFields,
    IServiceProvider services, UserAccess access) : Controller
{
    // ======================= Contact =======================
    [HttpGet("contact")]
    public async Task<IActionResult> Contact(int empNumber, CancellationToken ct)
    {
        if (await GuardAsync(empNumber, "contactDetails", "contact_details", p => p.Read) is { } deny) return deny;
        ViewBag.Countries = new SelectList(await org.GetCountriesAsync(ct), nameof(Country.Code), nameof(Country.DisplayName));
        return View(await profile.GetContactAsync(empNumber, ct));
    }

    [HttpPost("contact"), ValidateAntiForgeryToken]
    public async Task<IActionResult> Contact(int empNumber, ContactInput input, CancellationToken ct)
    {
        if (await GuardAsync(empNumber, "contactDetails", "contact_details", p => p.Update) is { } deny) return deny;
        if (!ModelState.IsValid)
        {
            TempData[Alerts.Error] = string.Join(" ", ModelState.Values.SelectMany(v => v.Errors).Select(e => e.ErrorMessage));
            return RedirectToAction(nameof(Contact), new { empNumber });
        }
        await profile.SaveContactAsync(empNumber, input, ct);
        return Saved(nameof(Contact), empNumber);
    }

    // ======================= Emergency contacts =======================
    [HttpGet("emergency")]
    public async Task<IActionResult> Emergency(int empNumber, decimal? edit, CancellationToken ct)
    {
        if (await GuardAsync(empNumber, "viewEmergencyContacts", "emergency_contacts", p => p.Read) is { } deny) return deny;
        var list = await profile.GetEmergencyContactsAsync(empNumber, ct);
        ViewBag.Edit = list.FirstOrDefault(x => x.SeqNo == edit) ?? new EmergencyContact { EmpNumber = empNumber };
        return View(list);
    }

    [HttpPost("emergency/save"), ValidateAntiForgeryToken]
    public async Task<IActionResult> SaveEmergency(int empNumber, EmergencyContact input, CancellationToken ct)
    {
        if (await GuardAsync(empNumber, "viewEmergencyContacts", "emergency_contacts", p => input.SeqNo == 0 ? p.Create : p.Update) is { } deny) return deny;
        input.EmpNumber = empNumber;
        await profile.SaveEmergencyContactAsync(input, ct);
        return Saved(nameof(Emergency), empNumber);
    }

    [HttpPost("emergency/delete"), ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteEmergency(int empNumber, decimal seq, CancellationToken ct)
    {
        if (await GuardAsync(empNumber, "viewEmergencyContacts", "emergency_contacts", p => p.Delete) is { } deny) return deny;
        await profile.DeleteEmergencyContactAsync(empNumber, seq, ct);
        return Deleted(nameof(Emergency), empNumber);
    }

    // ======================= Dependents =======================
    [HttpGet("dependents")]
    public async Task<IActionResult> Dependents(int empNumber, decimal? edit, CancellationToken ct)
    {
        if (await GuardAsync(empNumber, "viewDependents", "dependents", p => p.Read) is { } deny) return deny;
        var list = await profile.GetDependentsAsync(empNumber, ct);
        ViewBag.Edit = list.FirstOrDefault(x => x.SeqNo == edit) ?? new Dependent { EmpNumber = empNumber, RelationshipType = Dependent.Child };
        return View(list);
    }

    [HttpPost("dependents/save"), ValidateAntiForgeryToken]
    public async Task<IActionResult> SaveDependent(int empNumber, Dependent input, CancellationToken ct)
    {
        if (await GuardAsync(empNumber, "viewDependents", "dependents", p => input.SeqNo == 0 ? p.Create : p.Update) is { } deny) return deny;
        input.EmpNumber = empNumber;
        await profile.SaveDependentAsync(input, ct);
        return Saved(nameof(Dependents), empNumber);
    }

    [HttpPost("dependents/delete"), ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteDependent(int empNumber, decimal seq, CancellationToken ct)
    {
        if (await GuardAsync(empNumber, "viewDependents", "dependents", p => p.Delete) is { } deny) return deny;
        await profile.DeleteDependentAsync(empNumber, seq, ct);
        return Deleted(nameof(Dependents), empNumber);
    }

    // ======================= Immigration =======================
    [HttpGet("immigration")]
    public async Task<IActionResult> Immigration(int empNumber, decimal? edit, CancellationToken ct)
    {
        if (await GuardAsync(empNumber, "viewImmigration", "immigration", p => p.Read) is { } deny) return deny;
        var list = await profile.GetImmigrationAsync(empNumber, ct);
        var current = list.FirstOrDefault(x => x.SeqNo == edit) ?? new ImmigrationRecord { EmpNumber = empNumber, Type = 1 };
        ViewBag.Edit = current;
        ViewBag.Countries = new SelectList(await org.GetCountriesAsync(ct), nameof(Country.Code), nameof(Country.DisplayName), current.CountryCode);
        return View(list);
    }

    [HttpPost("immigration/save"), ValidateAntiForgeryToken]
    public async Task<IActionResult> SaveImmigration(int empNumber, ImmigrationRecord input, CancellationToken ct)
    {
        if (await GuardAsync(empNumber, "viewImmigration", "immigration", p => input.SeqNo == 0 ? p.Create : p.Update) is { } deny) return deny;
        input.EmpNumber = empNumber;
        await profile.SaveImmigrationAsync(input, ct);
        return Saved(nameof(Immigration), empNumber);
    }

    [HttpPost("immigration/delete"), ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteImmigration(int empNumber, decimal seq, CancellationToken ct)
    {
        if (await GuardAsync(empNumber, "viewImmigration", "immigration", p => p.Delete) is { } deny) return deny;
        await profile.DeleteImmigrationAsync(empNumber, seq, ct);
        return Deleted(nameof(Immigration), empNumber);
    }

    // ======================= Job =======================
    [HttpGet("job")]
    public async Task<IActionResult> Job(int empNumber, CancellationToken ct)
    {
        if (await GuardAsync(empNumber, "viewJobDetails", "job_details", p => p.Read) is { } deny) return deny;
        var info = await profile.GetJobAsync(empNumber, ct);
        ViewBag.Termination = info.Termination;
        ViewBag.CanTerminate = empNumber != access.EmpNumber && await access.CanAsync("terminateEmployement");
        ViewBag.JobTitles = new SelectList(await admin.GetActiveJobTitlesAsync(ct), nameof(JobTitle.Id), nameof(JobTitle.Title));
        ViewBag.Subunits = new SelectList(await admin.GetAllSubunitsAsync(ct), nameof(Subunit.Id), nameof(Subunit.Name));
        ViewBag.Locations = new SelectList(await admin.GetAllLocationsAsync(ct), nameof(Location.Id), nameof(Location.Name));
        ViewBag.Statuses = new SelectList(await Lookup<EmploymentStatus>(ct), "Id", "Name");
        ViewBag.Categories = new SelectList(await Lookup<JobCategory>(ct), "Id", "Name");
        ViewBag.Reasons = new SelectList(await profile.GetTerminationReasonsAsync(ct), nameof(TerminationReason.Id), nameof(TerminationReason.Name));
        return View(info.Job);
    }

    [HttpPost("job"), ValidateAntiForgeryToken]
    public async Task<IActionResult> Job(int empNumber, JobInput input, CancellationToken ct)
    {
        if (await GuardAsync(empNumber, "viewJobDetails", "job_details", p => p.Update) is { } deny) return deny;
        await profile.SaveJobAsync(empNumber, input, ct);
        return Saved(nameof(Job), empNumber);
    }

    [HttpPost("job/terminate"), ValidateAntiForgeryToken, RequireScreen("terminateEmployement")]
    public async Task<IActionResult> Terminate(int empNumber, TerminationInput input, CancellationToken ct)
    {
        if (empNumber == access.EmpNumber) throw new BusinessRuleException("Anda tidak bisa menterminasi diri sendiri.");
        if (await GuardAsync(empNumber, "viewJobDetails", "job_details", p => p.Update) is { } deny) return deny;
        await profile.TerminateAsync(empNumber, input, ct);
        TempData[Alerts.Success] = "Employee diterminasi.";
        return RedirectToAction(nameof(Job), new { empNumber });
    }

    [HttpPost("job/activate"), ValidateAntiForgeryToken, RequireScreen("terminateEmployement")]
    public async Task<IActionResult> Activate(int empNumber, CancellationToken ct)
    {
        if (await GuardAsync(empNumber, "viewJobDetails", "job_details", p => p.Update) is { } deny) return deny;
        await profile.ActivateAsync(empNumber, ct);
        TempData[Alerts.Success] = "Employee diaktifkan kembali.";
        return RedirectToAction(nameof(Job), new { empNumber });
    }

    // ======================= Report-to =======================
    [HttpGet("report-to")]
    public async Task<IActionResult> ReportTo(int empNumber, CancellationToken ct)
    {
        if (await GuardAsync(empNumber, "viewReportToDetails", "supervisor", p => p.Read) is { } deny) return deny;
        ViewBag.SupPerm = await PermAsync(empNumber, "supervisor");
        ViewBag.SubPerm = await PermAsync(empNumber, "subordinates");
        ViewBag.Methods = new SelectList(await profile.GetReportingMethodsAsync(ct), nameof(ReportingMethod.Id), nameof(ReportingMethod.Name));
        ViewBag.Employees = new SelectList(
            (await employees.GetAllAsync(ct: ct)).Where(e => e.EmpNumber != empNumber).Select(e => new { e.EmpNumber, Name = $"{e.FullName} ({e.EmployeeId})" }),
            "EmpNumber", "Name");
        return View(await profile.GetReportToAsync(empNumber, ct));
    }

    /// <param name="type">supervisor = tambah atasan untuk employee ini; subordinate = tambah bawahan.</param>
    [HttpPost("report-to/add"), ValidateAntiForgeryToken]
    public async Task<IActionResult> AddReportTo(int empNumber, string type, int otherEmpNumber, int methodId, CancellationToken ct)
    {
        var group = type == "subordinate" ? "subordinates" : "supervisor";
        if (await GuardAsync(empNumber, "viewReportToDetails", group, p => p.Create) is { } deny) return deny;
        if (type == "subordinate") await profile.AddReportToAsync(empNumber, otherEmpNumber, methodId, ct);
        else await profile.AddReportToAsync(otherEmpNumber, empNumber, methodId, ct);
        return Saved(nameof(ReportTo), empNumber);
    }

    [HttpPost("report-to/remove"), ValidateAntiForgeryToken]
    public async Task<IActionResult> RemoveReportTo(int empNumber, int supervisor, int subordinate, CancellationToken ct)
    {
        if (supervisor != empNumber && subordinate != empNumber) return BadRequest();
        var group = supervisor == empNumber ? "subordinates" : "supervisor";
        if (await GuardAsync(empNumber, "viewReportToDetails", group, p => p.Delete) is { } deny) return deny;
        await profile.RemoveReportToAsync(supervisor, subordinate, ct);
        return Deleted(nameof(ReportTo), empNumber);
    }

    // ======================= Qualifications =======================
    [HttpGet("qualifications")]
    public async Task<IActionResult> Qualifications(int empNumber, CancellationToken ct)
    {
        if (await GuardAsync(empNumber, "viewQualifications", "qualification_work", p => p.Read) is { } deny) return deny;
        var vm = new QualificationsViewModel
        {
            Work = await profile.GetWorkExperienceAsync(empNumber, ct),
            Education = await profile.GetEducationAsync(empNumber, ct),
            Skills = await profile.GetSkillsAsync(empNumber, ct),
            Languages = await profile.GetLanguagesAsync(empNumber, ct),
            Licenses = await profile.GetLicensesAsync(empNumber, ct),
            WorkPerm = await PermAsync(empNumber, "qualification_work"),
            EducationPerm = await PermAsync(empNumber, "qualification_education"),
            SkillPerm = await PermAsync(empNumber, "qualification_skills"),
            LanguagePerm = await PermAsync(empNumber, "qualification_languages"),
            LicensePerm = await PermAsync(empNumber, "qualification_license"),
        };
        ViewBag.Educations = new SelectList(await Lookup<Education>(ct), "Id", "Name");
        ViewBag.Skills = new SelectList(await Lookup<Skill>(ct), "Id", "Name");
        ViewBag.Languages = new SelectList(await Lookup<Language>(ct), "Id", "Name");
        ViewBag.Licenses = new SelectList(await Lookup<License>(ct), "Id", "Name");
        return View(vm);
    }

    [HttpPost("qualifications/work/save"), ValidateAntiForgeryToken]
    public async Task<IActionResult> SaveWork(int empNumber, WorkExperience input, CancellationToken ct)
    {
        if (await GuardAsync(empNumber, "viewQualifications", "qualification_work", p => input.SeqNo == 0 ? p.Create : p.Update) is { } deny) return deny;
        input.EmpNumber = empNumber;
        await profile.SaveWorkExperienceAsync(input, ct);
        return Saved(nameof(Qualifications), empNumber);
    }

    [HttpPost("qualifications/work/delete"), ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteWork(int empNumber, decimal seq, CancellationToken ct)
    {
        if (await GuardAsync(empNumber, "viewQualifications", "qualification_work", p => p.Delete) is { } deny) return deny;
        await profile.DeleteWorkExperienceAsync(empNumber, seq, ct);
        return Deleted(nameof(Qualifications), empNumber);
    }

    [HttpPost("qualifications/education/save"), ValidateAntiForgeryToken]
    public async Task<IActionResult> SaveEducation(int empNumber, EmpEducation input, CancellationToken ct)
    {
        if (await GuardAsync(empNumber, "viewQualifications", "qualification_education", p => input.Id == 0 ? p.Create : p.Update) is { } deny) return deny;
        input.EmpNumber = empNumber;
        await profile.SaveEducationAsync(input, ct);
        return Saved(nameof(Qualifications), empNumber);
    }

    [HttpPost("qualifications/education/delete"), ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteEducation(int empNumber, int educationRowId, CancellationToken ct)
    {
        if (await GuardAsync(empNumber, "viewQualifications", "qualification_education", p => p.Delete) is { } deny) return deny;
        await profile.DeleteEducationAsync(empNumber, educationRowId, ct);
        return Deleted(nameof(Qualifications), empNumber);
    }

    [HttpPost("qualifications/skill/save"), ValidateAntiForgeryToken]
    public async Task<IActionResult> SaveSkill(int empNumber, EmpSkill input, CancellationToken ct)
    {
        if (await GuardAsync(empNumber, "viewQualifications", "qualification_skills", p => p.Create || p.Update) is { } deny) return deny;
        input.EmpNumber = empNumber;
        await profile.SaveSkillAsync(input, ct);
        return Saved(nameof(Qualifications), empNumber);
    }

    [HttpPost("qualifications/skill/delete"), ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteSkill(int empNumber, int skillId, CancellationToken ct)
    {
        if (await GuardAsync(empNumber, "viewQualifications", "qualification_skills", p => p.Delete) is { } deny) return deny;
        await profile.DeleteSkillAsync(empNumber, skillId, ct);
        return Deleted(nameof(Qualifications), empNumber);
    }

    [HttpPost("qualifications/language/save"), ValidateAntiForgeryToken]
    public async Task<IActionResult> SaveLanguage(int empNumber, EmpLanguage input, CancellationToken ct)
    {
        if (await GuardAsync(empNumber, "viewQualifications", "qualification_languages", p => p.Create || p.Update) is { } deny) return deny;
        input.EmpNumber = empNumber;
        await profile.SaveLanguageAsync(input, ct);
        return Saved(nameof(Qualifications), empNumber);
    }

    [HttpPost("qualifications/language/delete"), ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteLanguage(int empNumber, int languageId, short fluency, CancellationToken ct)
    {
        if (await GuardAsync(empNumber, "viewQualifications", "qualification_languages", p => p.Delete) is { } deny) return deny;
        await profile.DeleteLanguageAsync(empNumber, languageId, fluency, ct);
        return Deleted(nameof(Qualifications), empNumber);
    }

    [HttpPost("qualifications/license/save"), ValidateAntiForgeryToken]
    public async Task<IActionResult> SaveLicense(int empNumber, EmpLicense input, CancellationToken ct)
    {
        if (await GuardAsync(empNumber, "viewQualifications", "qualification_license", p => p.Create || p.Update) is { } deny) return deny;
        input.EmpNumber = empNumber;
        await profile.SaveLicenseAsync(input, ct);
        return Saved(nameof(Qualifications), empNumber);
    }

    [HttpPost("qualifications/license/delete"), ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteLicense(int empNumber, int licenseId, CancellationToken ct)
    {
        if (await GuardAsync(empNumber, "viewQualifications", "qualification_license", p => p.Delete) is { } deny) return deny;
        await profile.DeleteLicenseAsync(empNumber, licenseId, ct);
        return Deleted(nameof(Qualifications), empNumber);
    }

    // ======================= Memberships =======================
    [HttpGet("memberships")]
    public async Task<IActionResult> Memberships(int empNumber, int? edit, CancellationToken ct)
    {
        if (await GuardAsync(empNumber, "viewMemberships", "membership", p => p.Read) is { } deny) return deny;
        var list = await profile.GetMembershipsAsync(empNumber, ct);
        var current = list.FirstOrDefault(x => x.Id == edit) ?? new EmpMembership { EmpNumber = empNumber };
        ViewBag.Edit = current;
        ViewBag.Memberships = new SelectList(await Lookup<Membership>(ct), "Id", "Name", current.Id == 0 ? null : current.MembershipId);
        return View(list);
    }

    [HttpPost("memberships/save"), ValidateAntiForgeryToken]
    public async Task<IActionResult> SaveMembership(int empNumber, EmpMembership input, CancellationToken ct)
    {
        if (await GuardAsync(empNumber, "viewMemberships", "membership", p => input.Id == 0 ? p.Create : p.Update) is { } deny) return deny;
        input.EmpNumber = empNumber;
        await profile.SaveMembershipAsync(input, ct);
        return Saved(nameof(Memberships), empNumber);
    }

    [HttpPost("memberships/delete"), ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteMembership(int empNumber, int membershipRowId, CancellationToken ct)
    {
        if (await GuardAsync(empNumber, "viewMemberships", "membership", p => p.Delete) is { } deny) return deny;
        await profile.DeleteMembershipAsync(empNumber, membershipRowId, ct);
        return Deleted(nameof(Memberships), empNumber);
    }

    // ======================= Attachments (semua tab) =======================
    [HttpPost("attachments/{section}"), ValidateAntiForgeryToken, RequestSizeLimit(2 * 1024 * 1024)]
    public async Task<IActionResult> UploadAttachment(int empNumber, string section, IFormFile? file, string? description, CancellationToken ct)
    {
        var s = PimSections.Find(section);
        if (s is null) return NotFound();
        if (await GuardAsync(empNumber, s.Screen, s.AttachmentDataGroup, p => p.Create) is { } deny) return deny;
        if (file is null || file.Length == 0) throw new BusinessRuleException("Pilih file yang akan diunggah.");
        if (file.Length > EmployeeFileService.MaxAttachmentBytes) throw new BusinessRuleException("Ukuran file maksimal 1 MB.");

        using var ms = new MemoryStream();
        await file.CopyToAsync(ms, ct);
        await files.AddAttachmentAsync(empNumber, s.Key, file.FileName, file.ContentType, ms.ToArray(), description,
            User.GetUserId(), User.GetDisplayName(), ct);
        TempData[Alerts.Success] = $"Lampiran {file.FileName} diunggah.";
        return RedirectToSection(s, empNumber);
    }

    [HttpGet("attachments/{attachId:int}/download")]
    public async Task<IActionResult> DownloadAttachment(int empNumber, int attachId, CancellationToken ct)
    {
        var s = PimSections.Find(await files.GetAttachmentScreenAsync(empNumber, attachId, ct));
        if (s is null) return NotFound();
        if (await GuardAsync(empNumber, s.Screen, s.AttachmentDataGroup, p => p.Read) is { } deny) return deny;
        var f = await files.GetAttachmentContentAsync(empNumber, attachId, ct);
        if (f is null) return NotFound();
        // Selalu sebagai unduhan (Content-Disposition: attachment) agar file HTML/SVG tidak dieksekusi di browser.
        Response.Headers["X-Content-Type-Options"] = "nosniff";
        return File(f.Content, "application/octet-stream", f.FileName);
    }

    [HttpPost("attachments/{attachId:int}/delete"), ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteAttachment(int empNumber, int attachId, CancellationToken ct)
    {
        var s = PimSections.Find(await files.GetAttachmentScreenAsync(empNumber, attachId, ct));
        if (s is null) return NotFound();
        if (await GuardAsync(empNumber, s.Screen, s.AttachmentDataGroup, p => p.Delete) is { } deny) return deny;
        await files.DeleteAttachmentAsync(empNumber, attachId, ct);
        TempData[Alerts.Success] = "Lampiran dihapus.";
        return RedirectToSection(s, empNumber);
    }

    // ======================= Custom fields (semua tab) =======================
    [HttpPost("custom/{section}"), ValidateAntiForgeryToken]
    public async Task<IActionResult> SaveCustomFields(int empNumber, string section, IFormCollection form, CancellationToken ct)
    {
        var s = PimSections.Find(section);
        if (s is null) return NotFound();
        if (await GuardAsync(empNumber, s.Screen, s.CustomFieldDataGroup, p => p.Update) is { } deny) return deny;

        var values = new Dictionary<int, string?>();
        for (var n = 1; n <= CustomField.MaxFields; n++)
            if (form.TryGetValue("custom_" + n, out var v)) values[n] = v.ToString();
        await customFields.SaveValuesAsync(empNumber, s.Key, values, ct);
        TempData[Alerts.Success] = "Custom field disimpan.";
        return RedirectToSection(s, empNumber);
    }

    // ======================= Photo =======================
    [HttpGet("photo")]
    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public async Task<IActionResult> Photo(int empNumber, CancellationToken ct)
    {
        if (empNumber != access.EmpNumber && !await access.ManagesAsync(empNumber)) return Forbid();
        if (!(await access.DataGroupAsync("photograph", empNumber)).Read) return Forbid();
        var p = await files.GetPhotoAsync(empNumber, ct);
        if (p is null)
            return Content("<svg xmlns='http://www.w3.org/2000/svg' viewBox='0 0 64 64'><rect width='64' height='64' fill='#e9ecef'/>" +
                           "<circle cx='32' cy='24' r='12' fill='#adb5bd'/><path d='M10 60c2-14 12-20 22-20s20 6 22 20z' fill='#adb5bd'/></svg>",
                           "image/svg+xml");
        Response.Headers["X-Content-Type-Options"] = "nosniff";
        return File(p.Content, p.ContentType);
    }

    [HttpGet("photo/edit")]
    public async Task<IActionResult> EditPhoto(int empNumber, CancellationToken ct)
    {
        if (await GuardAsync(empNumber, "viewPhotograph", "photograph", p => p.Read) is { } deny) return deny;
        ViewBag.HasPhoto = await files.HasPhotoAsync(empNumber, ct);
        return View("Photo");
    }

    [HttpPost("photo"), ValidateAntiForgeryToken, RequestSizeLimit(2 * 1024 * 1024)]
    public async Task<IActionResult> UploadPhoto(int empNumber, IFormFile? file, CancellationToken ct)
    {
        if (await GuardAsync(empNumber, "viewPhotograph", "photograph", p => p.Update) is { } deny) return deny;
        if (file is null || file.Length == 0) throw new BusinessRuleException("Pilih file foto.");
        if (file.Length > EmployeeFileService.MaxPhotoBytes) throw new BusinessRuleException("Ukuran foto maksimal 1 MB.");
        using var ms = new MemoryStream();
        await file.CopyToAsync(ms, ct);
        await files.SetPhotoAsync(empNumber, file.FileName, ms.ToArray(), ct);
        TempData[Alerts.Success] = "Foto profil diperbarui.";
        return RedirectToAction(nameof(EditPhoto), new { empNumber });
    }

    [HttpPost("photo/delete"), ValidateAntiForgeryToken]
    public async Task<IActionResult> DeletePhoto(int empNumber, CancellationToken ct)
    {
        if (await GuardAsync(empNumber, "viewPhotograph", "photograph", p => p.Delete) is { } deny) return deny;
        await files.DeletePhotoAsync(empNumber, ct);
        TempData[Alerts.Success] = "Foto profil dihapus.";
        return RedirectToAction(nameof(EditPhoto), new { empNumber });
    }

    private IActionResult RedirectToSection(PimSection s, int empNumber) => s.Key switch
    {
        "personal" => RedirectToAction("Details", "Employee", new { id = empNumber }),
        "salary" => RedirectToAction("EmployeeSalary", "Payroll", new { id = empNumber }),
        "contact" => RedirectToAction(nameof(Contact), new { empNumber }),
        "emergency" => RedirectToAction(nameof(Emergency), new { empNumber }),
        "dependents" => RedirectToAction(nameof(Dependents), new { empNumber }),
        "immigration" => RedirectToAction(nameof(Immigration), new { empNumber }),
        "job" => RedirectToAction(nameof(Job), new { empNumber }),
        "report-to" => RedirectToAction(nameof(ReportTo), new { empNumber }),
        "qualifications" => RedirectToAction(nameof(Qualifications), new { empNumber }),
        _ => RedirectToAction(nameof(Memberships), new { empNumber }),
    };

    // ======================= Helpers =======================
    /// <summary>
    /// Null = boleh. Syarat: punya screen tab, employee = diri sendiri atau dikelola (Admin/atasan),
    /// dan hak data group (self/others) sesuai aksi. Juga mengisi ViewBag.Employee &amp; ViewBag.Perm.
    /// </summary>
    private async Task<IActionResult?> GuardAsync(int empNumber, string screen, string dataGroup, Func<CrudPermission, bool> need)
    {
        if (!await access.CanAsync(screen)) return Forbid();
        if (empNumber != access.EmpNumber && !await access.ManagesAsync(empNumber)) return Forbid();
        var perm = await access.DataGroupAsync(dataGroup, empNumber);
        if (!need(perm)) return Forbid();

        var emp = await employees.GetByIdAsync(empNumber, HttpContext.RequestAborted);
        if (emp is null) return NotFound();
        ViewBag.Employee = emp;
        ViewBag.Perm = perm;
        return null;
    }

    private Task<CrudPermission> PermAsync(int empNumber, string dataGroup) => access.DataGroupAsync(dataGroup, empNumber);

    private Task<List<T>> Lookup<T>(CancellationToken ct) where T : class, INamedLookup, new() =>
        services.GetRequiredService<ILookupService<T>>().GetAllAsync(ct);

    private IActionResult Saved(string action, int empNumber)
    {
        TempData[Alerts.Success] = "Data berhasil disimpan.";
        return RedirectToAction(action, new { empNumber });
    }

    private IActionResult Deleted(string action, int empNumber)
    {
        TempData[Alerts.Success] = "Data berhasil dihapus.";
        return RedirectToAction(action, new { empNumber });
    }
}
