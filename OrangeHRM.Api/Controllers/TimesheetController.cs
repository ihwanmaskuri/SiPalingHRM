using Microsoft.AspNetCore.Mvc;
using OrangeHRM.Core.Security;
using OrangeHRM.Core.Services;

namespace OrangeHRM.Api.Controllers;

/// <summary>Time → Timesheets. Jam dalam desimal (1.5 = 1 jam 30 menit); disimpan sebagai detik.</summary>
[ApiController]
[Route("api/time/timesheets")]
public class TimesheetController(ITimesheetService timesheets, UserAccess access) : ControllerBase
{
    public record RowRequest(int ProjectId, int ActivityId, decimal?[] Hours, string?[]? Comments);
    public record ActionRequest(string? Comment);

    /// <summary>Timesheet milik sendiri untuk minggu yang memuat <paramref name="date"/> (dibuat bila belum ada).</summary>
    [HttpGet("my"), RequireScreen("viewMyTimesheet")]
    public async Task<ActionResult<TimesheetView>> My(DateTime? date, CancellationToken ct)
    {
        if (access.EmpNumber is not int me) return Forbid();
        return await timesheets.GetOrCreateAsync(me, date ?? DateTime.Today, ct);
    }

    [HttpGet("employee/{empNumber:int}"), RequireScreen("viewEmployeeTimesheet")]
    public async Task<ActionResult<TimesheetView>> ForEmployee(int empNumber, DateTime? date, CancellationToken ct)
    {
        if (!await access.ManagesAsync(empNumber)) return Forbid();
        return await timesheets.GetOrCreateAsync(empNumber, date ?? DateTime.Today, ct);
    }

    /// <summary>Daftar timesheet employee yang dikelola (Admin: semua). Default state SUBMITTED.</summary>
    [HttpGet, RequireScreen("viewEmployeeTimesheet")]
    public async Task<List<TimesheetListItem>> List(string? state, DateTime? from, DateTime? to, CancellationToken ct) =>
        await timesheets.ListAsync(await access.VisibleEmployeesAsync(includeSelf: false),
            state == "ALL" ? null : state ?? "SUBMITTED", from, to, ct);

    [HttpGet("activities"), RequireScreen("viewMyTimesheet", "viewEmployeeTimesheet")]
    public Task<List<ActivityOption>> Activities(CancellationToken ct) => timesheets.GetActivityOptionsAsync(ct);

    [HttpGet("{id:long}"), RequireScreen("viewMyTimesheet", "viewEmployeeTimesheet")]
    public async Task<ActionResult<TimesheetView>> Get(long id, CancellationToken ct)
    {
        var ts = await timesheets.GetAsync(id, ct);
        if (ts is null) return NotFound();
        return await CanAccessAsync(ts.EmpNumber) ? ts : Forbid();
    }

    /// <summary>Ganti seluruh isi timesheet dengan baris yang dikirim.</summary>
    [HttpPut("{id:long}/rows"), RequireScreen("viewMyTimesheet", "viewEmployeeTimesheet")]
    public async Task<ActionResult<TimesheetView>> SaveRows(long id, List<RowRequest> rows, CancellationToken ct)
    {
        var owner = await timesheets.GetOwnerAsync(id, ct);
        if (owner is null) return NotFound();
        if (!await CanAccessAsync(owner.Value)) return Forbid();
        await timesheets.SaveRowsAsync(id, rows.Select(r => new TimesheetRow
        {
            ProjectId = r.ProjectId, ActivityId = r.ActivityId,
            Hours = Pad(r.Hours), Comments = r.Comments is null ? new string?[7] : Pad(r.Comments),
        }).ToList(), ct);
        return (await timesheets.GetAsync(id, ct))!;
    }

    [HttpPost("{id:long}/submit"), RequireScreen("viewMyTimesheet", "viewEmployeeTimesheet")]
    public Task<IActionResult> Submit(long id, ActionRequest? r, CancellationToken ct) => ActAsync(id, "submit", r?.Comment, ct);

    [HttpPost("{id:long}/approve"), RequireScreen("viewEmployeeTimesheet")]
    public Task<IActionResult> Approve(long id, ActionRequest? r, CancellationToken ct) => ActAsync(id, "approve", r?.Comment, ct);

    [HttpPost("{id:long}/reject"), RequireScreen("viewEmployeeTimesheet")]
    public Task<IActionResult> Reject(long id, ActionRequest? r, CancellationToken ct) => ActAsync(id, "reject", r?.Comment, ct);

    [HttpPost("{id:long}/reset"), RequireScreen("viewEmployeeTimesheet")]
    public Task<IActionResult> Reset(long id, ActionRequest? r, CancellationToken ct) => ActAsync(id, "reset", r?.Comment, ct);

    private async Task<IActionResult> ActAsync(long id, string act, string? comment, CancellationToken ct)
    {
        var owner = await timesheets.GetOwnerAsync(id, ct);
        if (owner is null) return NotFound();
        var mine = owner == access.EmpNumber;
        var manages = !mine && await access.CanAsync("viewEmployeeTimesheet") && await access.ManagesAsync(owner.Value);
        switch (act)
        {
            case "submit" when mine || manages: await timesheets.SubmitAsync(id, access.UserId, comment, ct); break;
            case "approve" when manages: await timesheets.ApproveAsync(id, access.UserId, comment, ct); break;
            case "reject" when manages: await timesheets.RejectAsync(id, access.UserId, comment, ct); break;
            case "reset" when manages && access.IsAdmin: await timesheets.ResetAsync(id, access.UserId, comment, ct); break;
            default: return Forbid();
        }
        return Ok(await timesheets.GetAsync(id, ct));
    }

    private async Task<bool> CanAccessAsync(int empNumber) =>
        empNumber == access.EmpNumber ? await access.CanAsync("viewMyTimesheet")
            : await access.CanAsync("viewEmployeeTimesheet") && await access.ManagesAsync(empNumber);

    private static T?[] Pad<T>(T?[]? a) => (a ?? Array.Empty<T?>()).Concat(new T?[Math.Max(0, 7 - (a?.Length ?? 0))]).ToArray();
}
