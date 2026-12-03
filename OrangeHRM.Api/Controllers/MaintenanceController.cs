using Microsoft.AspNetCore.Mvc;
using OrangeHRM.Core;
using OrangeHRM.Core.Security;
using OrangeHRM.Core.Services;

namespace OrangeHRM.Api.Controllers;

/// <summary>Maintenance (Admin). Setiap aksi wajib menyertakan password user (konfirmasi ulang seperti OrangeHRM).</summary>
[ApiController]
[Route("api/maintenance")]
[RequireScreen("viewMaintenanceModule")]
public class MaintenanceController(IMaintenanceService maintenance, IAuthService auth, UserAccess access) : ControllerBase
{
    public record ConfirmRequest(string Password);

    [HttpGet("purge/employees"), RequireScreen("purgeEmployee")]
    public Task<List<PurgeCandidateItem>> Purgeable(string? name, CancellationToken ct) => maintenance.GetPurgeableEmployeesAsync(name, ct);

    [HttpPost("purge/employees/{empNumber:int}"), RequireScreen(ScreenAccess.Delete, "purgeEmployee")]
    public async Task<IActionResult> PurgeEmployee(int empNumber, ConfirmRequest r, CancellationToken ct)
    {
        await ConfirmAsync(r.Password, ct);
        await maintenance.PurgeEmployeeAsync(empNumber, ct);
        return NoContent();
    }

    [HttpPost("purge/vacancies/{vacancyId:int}/candidates"), RequireScreen("purgeCandidateData")]
    public async Task<IActionResult> PurgeCandidates(int vacancyId, ConfirmRequest r, CancellationToken ct)
    {
        await ConfirmAsync(r.Password, ct);
        return Ok(new { purged = await maintenance.PurgeCandidatesAsync(vacancyId, ct) });
    }

    [HttpPost("access-records/{empNumber:int}"), RequireScreen("accessEmployeeData")]
    public async Task<IActionResult> AccessRecords(int empNumber, ConfirmRequest r, CancellationToken ct)
    {
        await ConfirmAsync(r.Password, ct);
        return Ok(await maintenance.ExportEmployeeDataAsync(empNumber, ct));
    }

    private async Task ConfirmAsync(string password, CancellationToken ct)
    {
        var user = User.Identity?.Name is { } name ? await auth.ValidateAsync(name, password ?? "", ct) : null;
        if (user is null || user.UserId != access.UserId) throw new BusinessRuleException("Password salah.");
    }
}
