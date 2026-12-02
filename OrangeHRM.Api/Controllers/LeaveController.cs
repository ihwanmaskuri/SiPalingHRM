using Microsoft.AspNetCore.Mvc;
using OrangeHRM.Core.Models;
using OrangeHRM.Core.Security;
using OrangeHRM.Core.Services;
using OrangeHRM.Entities;

namespace OrangeHRM.Api.Controllers;

[ApiController]
[Route("api/leave")]
public class LeaveController(ILeaveService leave, UserAccess access) : ControllerBase
{
    public class LeaveApplyRequest : LeaveApplyModel
    {
        /// <summary>Isi untuk assign cuti ke employee lain (Admin / atasan); kosong = diri sendiri.</summary>
        public int? EmpNumber { get; set; }
    }

    [HttpGet("types")]
    public Task<List<LeaveType>> GetLeaveTypes(CancellationToken ct) => leave.GetActiveLeaveTypesAsync(ct);

    /// <summary>scope=my: cuti sendiri; scope=team: Admin semua, Supervisor bawahan.</summary>
    [HttpGet("requests"), RequireScreen("viewLeaveList", "viewMyLeaveList")]
    public async Task<ActionResult<List<LeaveRequestSummary>>> GetRequests(string scope = "my", CancellationToken ct = default)
    {
        if (scope == "team")
        {
            if (!await access.CanAsync("viewLeaveList")) return Forbid();
            var managed = access.IsAdmin ? null : (await access.SubordinatesAsync()).ToHashSet();
            var canChange = await access.CanAsync("changeLeaveStatus");
            return await leave.GetRequestsAsync(await access.VisibleEmployeesAsync(includeSelf: false),
                e => canChange && e != access.EmpNumber && (managed is null || managed.Contains(e)), ct);
        }
        if (access.EmpNumber is not int me) return Forbid();
        return await leave.GetRequestsAsync(new[] { me }, _ => false, ct);
    }

    [HttpPost("requests"), RequireScreen("applyLeave", "assignLeave")]
    public async Task<ActionResult<object>> Apply(LeaveApplyRequest request, CancellationToken ct)
    {
        var empNumber = request.EmpNumber ?? access.EmpNumber;
        if (empNumber is null) return BadRequest(new ProblemDetails { Title = "EmpNumber wajib diisi" });
        var allowed = empNumber == access.EmpNumber
            ? await access.CanAsync("applyLeave")
            : await access.CanAsync("assignLeave") && await access.ManagesAsync(empNumber.Value);
        if (!allowed) return Forbid();

        var created = await leave.ApplyAsync(empNumber.Value, request, access.UserId, ct);
        return Created($"/api/leave/requests/{created.Id}", new { created.Id, created.EmpNumber, Days = created.Leaves.Count });
    }

    [HttpPost("requests/{id:long}/cancel"), RequireScreen("changeLeaveStatus")]
    public async Task<IActionResult> Cancel(long id, CancellationToken ct)
    {
        var owner = await leave.GetRequestOwnerAsync(id, ct);
        if (owner is null) return NotFound();
        if (owner != access.EmpNumber && !await access.ManagesAsync(owner.Value)) return Forbid();
        await leave.CancelAsync(id, null, ct);
        return NoContent();
    }

    [HttpPost("requests/{id:long}/approve"), RequireScreen("changeLeaveStatus")]
    public Task<IActionResult> Approve(long id, CancellationToken ct) => ChangeAsync(id, true, ct);

    [HttpPost("requests/{id:long}/reject"), RequireScreen("changeLeaveStatus")]
    public Task<IActionResult> Reject(long id, CancellationToken ct) => ChangeAsync(id, false, ct);

    public record CommentRequest(string Comment);

    [HttpGet("requests/{id:long}"), RequireScreen("viewLeaveRequest")]
    public async Task<ActionResult<LeaveRequestDetail>> GetRequest(long id, CancellationToken ct)
    {
        var owner = await leave.GetRequestOwnerAsync(id, ct);
        if (owner is null) return NotFound();
        if (owner != access.EmpNumber && !await access.ManagesAsync(owner.Value)) return Forbid();
        return (await leave.GetRequestDetailAsync(id, ct))!;
    }

    /// <summary>Aksi per hari cuti: approve | reject | cancel.</summary>
    [HttpPost("days/{leaveId:int}/{dayAction}"), RequireScreen("changeLeaveStatus")]
    public async Task<IActionResult> DayAction(int leaveId, string dayAction, CancellationToken ct)
    {
        var owner = await leave.GetLeaveOwnerAsync(leaveId, ct);
        if (owner is null) return NotFound();
        var mine = owner == access.EmpNumber;
        var allowed = dayAction == "cancel" ? mine || await access.ManagesAsync(owner.Value) : !mine && await access.ManagesAsync(owner.Value);
        if (!allowed) return Forbid();
        await leave.ChangeLeaveDayAsync(leaveId, dayAction, ct);
        return NoContent();
    }

    [HttpPost("requests/{id:long}/comments"), RequireScreen("viewLeaveRequest")]
    public async Task<IActionResult> AddComment(long id, CommentRequest req, CancellationToken ct)
    {
        var owner = await leave.GetRequestOwnerAsync(id, ct);
        if (owner is null) return NotFound();
        if (owner != access.EmpNumber && !await access.ManagesAsync(owner.Value)) return Forbid();
        await leave.AddRequestCommentAsync(id, req.Comment, access.UserId, access.EmpNumber, ct);
        return NoContent();
    }

    private async Task<IActionResult> ChangeAsync(long id, bool approve, CancellationToken ct)
    {
        var owner = await leave.GetRequestOwnerAsync(id, ct);
        if (owner is null) return NotFound();
        if (owner == access.EmpNumber || !await access.ManagesAsync(owner.Value)) return Forbid();
        if (approve) await leave.ApproveAsync(id, ct); else await leave.RejectAsync(id, ct);
        return NoContent();
    }
}
