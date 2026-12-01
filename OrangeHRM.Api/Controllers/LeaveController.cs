using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using OrangeHRM.Api.Infrastructure;
using OrangeHRM.Core.Models;
using OrangeHRM.Core.Services;
using OrangeHRM.Entities;

namespace OrangeHRM.Api.Controllers;

[ApiController]
[Route("api/leave")]
public class LeaveController(ILeaveService leave) : ControllerBase
{
    public class LeaveApplyRequest : LeaveApplyModel
    {
        /// <summary>Hanya dipakai bila pemanggil Admin; selain itu selalu employee pemilik token.</summary>
        public int? EmpNumber { get; set; }
    }

    [HttpGet("types")]
    public Task<List<LeaveType>> GetLeaveTypes(CancellationToken ct) => leave.GetActiveLeaveTypesAsync(ct);

    /// <summary>Admin: semua pengajuan; user lain: miliknya sendiri.</summary>
    [HttpGet("requests")]
    public async Task<ActionResult<List<LeaveRequestSummary>>> GetRequests(CancellationToken ct)
    {
        var isAdmin = User.IsAdmin();
        var empNumber = User.GetEmpNumber();
        if (!isAdmin && empNumber is null) return Forbid();
        return await leave.GetRequestsAsync(isAdmin ? null : empNumber, isAdmin, ct);
    }

    [HttpPost("requests")]
    public async Task<ActionResult<object>> Apply(LeaveApplyRequest request, CancellationToken ct)
    {
        var empNumber = User.IsAdmin() ? request.EmpNumber ?? User.GetEmpNumber() : User.GetEmpNumber();
        if (empNumber is null) return BadRequest(new ProblemDetails { Title = "EmpNumber wajib diisi" });

        var created = await leave.ApplyAsync(empNumber.Value, request, User.GetUserId(), ct);
        return Created($"/api/leave/requests/{created.Id}", new { created.Id, created.EmpNumber, Days = created.Leaves.Count });
    }

    [HttpPost("requests/{id:long}/cancel")]
    public async Task<IActionResult> Cancel(long id, CancellationToken ct)
    {
        int? owner = User.IsAdmin() ? null : User.GetEmpNumber() ?? -1;
        return await leave.CancelAsync(id, owner, ct) ? NoContent() : NotFound();
    }

    [HttpPost("requests/{id:long}/approve"), Authorize(Roles = "Admin")]
    public async Task<IActionResult> Approve(long id, CancellationToken ct) =>
        await leave.ApproveAsync(id, ct) ? NoContent() : NotFound();

    [HttpPost("requests/{id:long}/reject"), Authorize(Roles = "Admin")]
    public async Task<IActionResult> Reject(long id, CancellationToken ct) =>
        await leave.RejectAsync(id, ct) ? NoContent() : NotFound();
}
