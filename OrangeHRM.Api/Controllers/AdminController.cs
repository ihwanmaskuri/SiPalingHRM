using Microsoft.AspNetCore.Mvc;
using OrangeHRM.Core.Security;
using OrangeHRM.Core.Services;
using OrangeHRM.Entities;

namespace OrangeHRM.Api.Controllers;

[ApiController]
[Route("api/admin")]
public class AdminController(IAdminService admin) : ControllerBase
{
    /// <summary>Daftar job title (lookup, semua user login).</summary>
    [HttpGet("jobtitles")]
    public Task<List<JobTitle>> GetJobTitles(CancellationToken ct) => admin.GetActiveJobTitlesAsync(ct);

    [HttpPost("jobtitles"), RequireScreen("saveJobTitle")]
    public Task<JobTitle> CreateJobTitle(JobTitle jobTitle, CancellationToken ct) => admin.CreateJobTitleAsync(jobTitle, ct);

    [HttpDelete("jobtitles/{id:int}"), RequireScreen("deleteJobTitle")]
    public async Task<IActionResult> DeleteJobTitle(int id, CancellationToken ct) =>
        await admin.DeleteJobTitleAsync(id, ct) ? NoContent() : NotFound();

    [HttpGet("subunits")]
    public Task<List<Subunit>> GetSubunits(CancellationToken ct) => admin.GetAllSubunitsAsync(ct);

    [HttpGet("locations")]
    public Task<List<Location>> GetLocations(CancellationToken ct) => admin.GetAllLocationsAsync(ct);

    [HttpGet("leavetypes")]
    public Task<List<LeaveType>> GetLeaveTypes(CancellationToken ct) => admin.GetLeaveTypesAsync(ct);
}
