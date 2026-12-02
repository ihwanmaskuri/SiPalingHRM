using Microsoft.AspNetCore.Mvc;
using OrangeHRM.Core.Models;
using OrangeHRM.Core.Security;
using OrangeHRM.Core.Services;
using OrangeHRM.Entities;

namespace OrangeHRM.Api.Controllers;

/// <summary>
/// Tab profil employee (PIM). Hak akses: screen tab + data group (self / employee yang dikelola).
/// Untuk tabel ber-seq: seqNo = 0 berarti tambah baru.
/// </summary>
[ApiController]
[Route("api/employees/{empNumber:int}")]
public class PimController(IEmployeeProfileService profile, IEmployeeFileService files, ICustomFieldService customFields,
    UserAccess access) : ControllerBase
{
    public record ReportToRequest(int OtherEmpNumber, int MethodId);

    // ---- Contact ----
    [HttpGet("contact")]
    public async Task<ActionResult<ContactInput>> GetContact(int empNumber, CancellationToken ct)
    {
        if (await Deny(empNumber, "contactDetails", "contact_details", p => p.Read) is { } d) return d;
        return await profile.GetContactAsync(empNumber, ct);
    }

    [HttpPut("contact")]
    public async Task<IActionResult> SaveContact(int empNumber, ContactInput input, CancellationToken ct)
    {
        if (await Deny(empNumber, "contactDetails", "contact_details", p => p.Update) is { } d) return d;
        await profile.SaveContactAsync(empNumber, input, ct);
        return NoContent();
    }

    // ---- Emergency / dependents / immigration ----
    [HttpGet("emergency-contacts")]
    public async Task<ActionResult<List<EmergencyContact>>> GetEmergency(int empNumber, CancellationToken ct)
    {
        if (await Deny(empNumber, "viewEmergencyContacts", "emergency_contacts", p => p.Read) is { } d) return d;
        return await profile.GetEmergencyContactsAsync(empNumber, ct);
    }

    [HttpPost("emergency-contacts")]
    public async Task<ActionResult<EmergencyContact>> SaveEmergency(int empNumber, EmergencyContact input, CancellationToken ct)
    {
        if (await Deny(empNumber, "viewEmergencyContacts", "emergency_contacts", p => input.SeqNo == 0 ? p.Create : p.Update) is { } d) return d;
        input.EmpNumber = empNumber;
        return await profile.SaveEmergencyContactAsync(input, ct);
    }

    [HttpDelete("emergency-contacts/{seq}")]
    public async Task<IActionResult> DeleteEmergency(int empNumber, decimal seq, CancellationToken ct)
    {
        if (await Deny(empNumber, "viewEmergencyContacts", "emergency_contacts", p => p.Delete) is { } d) return d;
        return await profile.DeleteEmergencyContactAsync(empNumber, seq, ct) ? NoContent() : NotFound();
    }

    [HttpGet("dependents")]
    public async Task<ActionResult<List<Dependent>>> GetDependents(int empNumber, CancellationToken ct)
    {
        if (await Deny(empNumber, "viewDependents", "dependents", p => p.Read) is { } d) return d;
        return await profile.GetDependentsAsync(empNumber, ct);
    }

    [HttpPost("dependents")]
    public async Task<ActionResult<Dependent>> SaveDependent(int empNumber, Dependent input, CancellationToken ct)
    {
        if (await Deny(empNumber, "viewDependents", "dependents", p => input.SeqNo == 0 ? p.Create : p.Update) is { } d) return d;
        input.EmpNumber = empNumber;
        return await profile.SaveDependentAsync(input, ct);
    }

    [HttpDelete("dependents/{seq}")]
    public async Task<IActionResult> DeleteDependent(int empNumber, decimal seq, CancellationToken ct)
    {
        if (await Deny(empNumber, "viewDependents", "dependents", p => p.Delete) is { } d) return d;
        return await profile.DeleteDependentAsync(empNumber, seq, ct) ? NoContent() : NotFound();
    }

    [HttpGet("immigration")]
    public async Task<ActionResult<List<ImmigrationRecord>>> GetImmigration(int empNumber, CancellationToken ct)
    {
        if (await Deny(empNumber, "viewImmigration", "immigration", p => p.Read) is { } d) return d;
        return await profile.GetImmigrationAsync(empNumber, ct);
    }

    [HttpPost("immigration")]
    public async Task<ActionResult<ImmigrationRecord>> SaveImmigration(int empNumber, ImmigrationRecord input, CancellationToken ct)
    {
        if (await Deny(empNumber, "viewImmigration", "immigration", p => input.SeqNo == 0 ? p.Create : p.Update) is { } d) return d;
        input.EmpNumber = empNumber;
        return await profile.SaveImmigrationAsync(input, ct);
    }

    [HttpDelete("immigration/{seq}")]
    public async Task<IActionResult> DeleteImmigration(int empNumber, decimal seq, CancellationToken ct)
    {
        if (await Deny(empNumber, "viewImmigration", "immigration", p => p.Delete) is { } d) return d;
        return await profile.DeleteImmigrationAsync(empNumber, seq, ct) ? NoContent() : NotFound();
    }

    // ---- Job ----
    [HttpGet("job")]
    public async Task<ActionResult<JobInfo>> GetJob(int empNumber, CancellationToken ct)
    {
        if (await Deny(empNumber, "viewJobDetails", "job_details", p => p.Read) is { } d) return d;
        return await profile.GetJobAsync(empNumber, ct);
    }

    [HttpPut("job")]
    public async Task<IActionResult> SaveJob(int empNumber, JobInput input, CancellationToken ct)
    {
        if (await Deny(empNumber, "viewJobDetails", "job_details", p => p.Update) is { } d) return d;
        await profile.SaveJobAsync(empNumber, input, ct);
        return NoContent();
    }

    [HttpPost("job/terminate"), RequireScreen("terminateEmployement")]
    public async Task<IActionResult> Terminate(int empNumber, TerminationInput input, CancellationToken ct)
    {
        if (empNumber == access.EmpNumber) return BadRequest(new ProblemDetails { Title = "Tidak bisa menterminasi diri sendiri." });
        if (await Deny(empNumber, "viewJobDetails", "job_details", p => p.Update) is { } d) return d;
        await profile.TerminateAsync(empNumber, input, ct);
        return NoContent();
    }

    [HttpPost("job/activate"), RequireScreen("terminateEmployement")]
    public async Task<IActionResult> Activate(int empNumber, CancellationToken ct)
    {
        if (await Deny(empNumber, "viewJobDetails", "job_details", p => p.Update) is { } d) return d;
        await profile.ActivateAsync(empNumber, ct);
        return NoContent();
    }

    // ---- Report-to ----
    [HttpGet("report-to")]
    public async Task<ActionResult<ReportToInfo>> GetReportTo(int empNumber, CancellationToken ct)
    {
        if (await Deny(empNumber, "viewReportToDetails", "supervisor", p => p.Read) is { } d) return d;
        return await profile.GetReportToAsync(empNumber, ct);
    }

    [HttpPost("supervisors")]
    public async Task<IActionResult> AddSupervisor(int empNumber, ReportToRequest req, CancellationToken ct)
    {
        if (await Deny(empNumber, "viewReportToDetails", "supervisor", p => p.Create) is { } d) return d;
        await profile.AddReportToAsync(req.OtherEmpNumber, empNumber, req.MethodId, ct);
        return NoContent();
    }

    [HttpPost("subordinates")]
    public async Task<IActionResult> AddSubordinate(int empNumber, ReportToRequest req, CancellationToken ct)
    {
        if (await Deny(empNumber, "viewReportToDetails", "subordinates", p => p.Create) is { } d) return d;
        await profile.AddReportToAsync(empNumber, req.OtherEmpNumber, req.MethodId, ct);
        return NoContent();
    }

    [HttpDelete("supervisors/{supervisor:int}")]
    public async Task<IActionResult> RemoveSupervisor(int empNumber, int supervisor, CancellationToken ct)
    {
        if (await Deny(empNumber, "viewReportToDetails", "supervisor", p => p.Delete) is { } d) return d;
        return await profile.RemoveReportToAsync(supervisor, empNumber, ct) ? NoContent() : NotFound();
    }

    [HttpDelete("subordinates/{subordinate:int}")]
    public async Task<IActionResult> RemoveSubordinate(int empNumber, int subordinate, CancellationToken ct)
    {
        if (await Deny(empNumber, "viewReportToDetails", "subordinates", p => p.Delete) is { } d) return d;
        return await profile.RemoveReportToAsync(empNumber, subordinate, ct) ? NoContent() : NotFound();
    }

    // ---- Qualifications ----
    [HttpGet("qualifications")]
    public async Task<IActionResult> GetQualifications(int empNumber, CancellationToken ct)
    {
        if (await Deny(empNumber, "viewQualifications", "qualification_work", p => p.Read) is { } d) return d;
        return Ok(new
        {
            work = await profile.GetWorkExperienceAsync(empNumber, ct),
            education = await profile.GetEducationAsync(empNumber, ct),
            skills = await profile.GetSkillsAsync(empNumber, ct),
            languages = await profile.GetLanguagesAsync(empNumber, ct),
            licenses = await profile.GetLicensesAsync(empNumber, ct),
        });
    }

    [HttpPost("qualifications/work")]
    public async Task<IActionResult> SaveWork(int empNumber, WorkExperience input, CancellationToken ct)
    {
        if (await Deny(empNumber, "viewQualifications", "qualification_work", p => input.SeqNo == 0 ? p.Create : p.Update) is { } d) return d;
        input.EmpNumber = empNumber;
        return Ok(await profile.SaveWorkExperienceAsync(input, ct));
    }

    [HttpDelete("qualifications/work/{seq}")]
    public async Task<IActionResult> DeleteWork(int empNumber, decimal seq, CancellationToken ct)
    {
        if (await Deny(empNumber, "viewQualifications", "qualification_work", p => p.Delete) is { } d) return d;
        return await profile.DeleteWorkExperienceAsync(empNumber, seq, ct) ? NoContent() : NotFound();
    }

    [HttpPost("qualifications/education")]
    public async Task<IActionResult> SaveEducation(int empNumber, EmpEducation input, CancellationToken ct)
    {
        if (await Deny(empNumber, "viewQualifications", "qualification_education", p => input.Id == 0 ? p.Create : p.Update) is { } d) return d;
        input.EmpNumber = empNumber;
        return Ok(await profile.SaveEducationAsync(input, ct));
    }

    [HttpDelete("qualifications/education/{rowId:int}")]
    public async Task<IActionResult> DeleteEducation(int empNumber, int rowId, CancellationToken ct)
    {
        if (await Deny(empNumber, "viewQualifications", "qualification_education", p => p.Delete) is { } d) return d;
        return await profile.DeleteEducationAsync(empNumber, rowId, ct) ? NoContent() : NotFound();
    }

    [HttpPut("qualifications/skills")]
    public async Task<IActionResult> SaveSkill(int empNumber, EmpSkill input, CancellationToken ct)
    {
        if (await Deny(empNumber, "viewQualifications", "qualification_skills", p => p.Create || p.Update) is { } d) return d;
        input.EmpNumber = empNumber;
        await profile.SaveSkillAsync(input, ct);
        return NoContent();
    }

    [HttpDelete("qualifications/skills/{skillId:int}")]
    public async Task<IActionResult> DeleteSkill(int empNumber, int skillId, CancellationToken ct)
    {
        if (await Deny(empNumber, "viewQualifications", "qualification_skills", p => p.Delete) is { } d) return d;
        return await profile.DeleteSkillAsync(empNumber, skillId, ct) ? NoContent() : NotFound();
    }

    [HttpPut("qualifications/languages")]
    public async Task<IActionResult> SaveLanguage(int empNumber, EmpLanguage input, CancellationToken ct)
    {
        if (await Deny(empNumber, "viewQualifications", "qualification_languages", p => p.Create || p.Update) is { } d) return d;
        input.EmpNumber = empNumber;
        await profile.SaveLanguageAsync(input, ct);
        return NoContent();
    }

    [HttpDelete("qualifications/languages/{languageId:int}/{fluency:int}")]
    public async Task<IActionResult> DeleteLanguage(int empNumber, int languageId, short fluency, CancellationToken ct)
    {
        if (await Deny(empNumber, "viewQualifications", "qualification_languages", p => p.Delete) is { } d) return d;
        return await profile.DeleteLanguageAsync(empNumber, languageId, fluency, ct) ? NoContent() : NotFound();
    }

    [HttpPut("qualifications/licenses")]
    public async Task<IActionResult> SaveLicense(int empNumber, EmpLicense input, CancellationToken ct)
    {
        if (await Deny(empNumber, "viewQualifications", "qualification_license", p => p.Create || p.Update) is { } d) return d;
        input.EmpNumber = empNumber;
        await profile.SaveLicenseAsync(input, ct);
        return NoContent();
    }

    [HttpDelete("qualifications/licenses/{licenseId:int}")]
    public async Task<IActionResult> DeleteLicense(int empNumber, int licenseId, CancellationToken ct)
    {
        if (await Deny(empNumber, "viewQualifications", "qualification_license", p => p.Delete) is { } d) return d;
        return await profile.DeleteLicenseAsync(empNumber, licenseId, ct) ? NoContent() : NotFound();
    }

    // ---- Memberships ----
    [HttpGet("memberships")]
    public async Task<ActionResult<List<EmpMembership>>> GetMemberships(int empNumber, CancellationToken ct)
    {
        if (await Deny(empNumber, "viewMemberships", "membership", p => p.Read) is { } d) return d;
        return await profile.GetMembershipsAsync(empNumber, ct);
    }

    [HttpPost("memberships")]
    public async Task<ActionResult<EmpMembership>> SaveMembership(int empNumber, EmpMembership input, CancellationToken ct)
    {
        if (await Deny(empNumber, "viewMemberships", "membership", p => input.Id == 0 ? p.Create : p.Update) is { } d) return d;
        input.EmpNumber = empNumber;
        return await profile.SaveMembershipAsync(input, ct);
    }

    [HttpDelete("memberships/{rowId:int}")]
    public async Task<IActionResult> DeleteMembership(int empNumber, int rowId, CancellationToken ct)
    {
        if (await Deny(empNumber, "viewMemberships", "membership", p => p.Delete) is { } d) return d;
        return await profile.DeleteMembershipAsync(empNumber, rowId, ct) ? NoContent() : NotFound();
    }

    // ---- Attachments ----
    [HttpGet("attachments/{section}")]
    public async Task<ActionResult<List<AttachmentInfo>>> GetAttachments(int empNumber, string section, CancellationToken ct)
    {
        var s = PimSections.Find(section);
        if (s is null) return NotFound();
        if (await Deny(empNumber, s.Screen, s.AttachmentDataGroup, p => p.Read) is { } d) return d;
        return await files.GetAttachmentsAsync(empNumber, s.Key, ct);
    }

    [HttpPost("attachments/{section}"), RequestSizeLimit(2 * 1024 * 1024)]
    public async Task<ActionResult<AttachmentInfo>> Upload(int empNumber, string section, IFormFile file, [FromForm] string? description, CancellationToken ct)
    {
        var s = PimSections.Find(section);
        if (s is null) return NotFound();
        if (await Deny(empNumber, s.Screen, s.AttachmentDataGroup, p => p.Create) is { } d) return d;
        using var ms = new MemoryStream();
        await file.CopyToAsync(ms, ct);
        return await files.AddAttachmentAsync(empNumber, s.Key, file.FileName, file.ContentType, ms.ToArray(), description,
            access.UserId, User.Identity?.Name, ct);
    }

    [HttpGet("attachments/file/{attachId:int}")]
    public async Task<IActionResult> Download(int empNumber, int attachId, CancellationToken ct)
    {
        var s = PimSections.Find(await files.GetAttachmentScreenAsync(empNumber, attachId, ct));
        if (s is null) return NotFound();
        if (await Deny(empNumber, s.Screen, s.AttachmentDataGroup, p => p.Read) is { } d) return d;
        var f = await files.GetAttachmentContentAsync(empNumber, attachId, ct);
        return f is null ? NotFound() : File(f.Content, "application/octet-stream", f.FileName);
    }

    [HttpDelete("attachments/file/{attachId:int}")]
    public async Task<IActionResult> DeleteAttachment(int empNumber, int attachId, CancellationToken ct)
    {
        var s = PimSections.Find(await files.GetAttachmentScreenAsync(empNumber, attachId, ct));
        if (s is null) return NotFound();
        if (await Deny(empNumber, s.Screen, s.AttachmentDataGroup, p => p.Delete) is { } d) return d;
        await files.DeleteAttachmentAsync(empNumber, attachId, ct);
        return NoContent();
    }

    // ---- Photo ----
    [HttpGet("photo")]
    public async Task<IActionResult> GetPhoto(int empNumber, CancellationToken ct)
    {
        if (await Deny(empNumber, "viewPhotograph", "photograph", p => p.Read) is { } d) return d;
        var f = await files.GetPhotoAsync(empNumber, ct);
        return f is null ? NotFound() : File(f.Content, f.ContentType);
    }

    [HttpPut("photo"), RequestSizeLimit(2 * 1024 * 1024)]
    public async Task<IActionResult> PutPhoto(int empNumber, IFormFile file, CancellationToken ct)
    {
        if (await Deny(empNumber, "viewPhotograph", "photograph", p => p.Update) is { } d) return d;
        using var ms = new MemoryStream();
        await file.CopyToAsync(ms, ct);
        await files.SetPhotoAsync(empNumber, file.FileName, ms.ToArray(), ct);
        return NoContent();
    }

    [HttpDelete("photo")]
    public async Task<IActionResult> DeletePhoto(int empNumber, CancellationToken ct)
    {
        if (await Deny(empNumber, "viewPhotograph", "photograph", p => p.Delete) is { } d) return d;
        await files.DeletePhotoAsync(empNumber, ct);
        return NoContent();
    }

    // ---- Custom field values ----
    [HttpGet("custom/{section}")]
    public async Task<ActionResult<Dictionary<int, string?>>> GetCustom(int empNumber, string section, CancellationToken ct)
    {
        var s = PimSections.Find(section);
        if (s is null) return NotFound();
        if (await Deny(empNumber, s.Screen, s.CustomFieldDataGroup, p => p.Read) is { } d) return d;
        return await customFields.GetValuesAsync(empNumber, s.Key, ct);
    }

    /// <summary>Body: { "1": "nilai", "3": "pilihan" } (key = field_num).</summary>
    [HttpPut("custom/{section}")]
    public async Task<IActionResult> PutCustom(int empNumber, string section, Dictionary<int, string?> values, CancellationToken ct)
    {
        var s = PimSections.Find(section);
        if (s is null) return NotFound();
        if (await Deny(empNumber, s.Screen, s.CustomFieldDataGroup, p => p.Update) is { } d) return d;
        await customFields.SaveValuesAsync(empNumber, s.Key, values, ct);
        return NoContent();
    }

    /// <summary>Null = boleh; selain itu 403.</summary>
    private async Task<ActionResult?> Deny(int empNumber, string screen, string dataGroup, Func<CrudPermission, bool> need)
    {
        if (!await access.CanAsync(screen)) return Forbid();
        if (empNumber != access.EmpNumber && !await access.ManagesAsync(empNumber)) return Forbid();
        return need(await access.DataGroupAsync(dataGroup, empNumber)) ? null : Forbid();
    }
}
