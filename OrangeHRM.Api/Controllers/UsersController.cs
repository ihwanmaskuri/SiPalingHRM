using Microsoft.AspNetCore.Mvc;
using OrangeHRM.Core.Security;
using OrangeHRM.Core.Services;

namespace OrangeHRM.Api.Controllers;

/// <summary>Admin → User Management.</summary>
[ApiController]
[Route("api/users")]
public class UsersController(IUserService users, UserAccess access) : ControllerBase
{
    public record ChangePasswordRequest(string CurrentPassword, string NewPassword);

    [HttpGet, RequireScreen("viewSystemUsers")]
    public Task<List<UserListItem>> Get(string? userName, int? roleId, bool? enabled, CancellationToken ct) =>
        users.GetUsersAsync(userName, roleId, enabled, ct);

    [HttpGet("{id:int}"), RequireScreen("viewSystemUsers")]
    public async Task<ActionResult<UserInput>> Get(int id, CancellationToken ct) =>
        await users.GetForEditAsync(id, ct) is { } u ? u : NotFound();

    [HttpPost, RequireScreen("saveSystemUser")]
    public async Task<IActionResult> Create(UserInput input, CancellationToken ct)
    {
        input.Id = 0;
        var created = await users.CreateAsync(input, access.UserId, ct);
        return CreatedAtAction(nameof(Get), new { id = created.Id }, new { created.Id, created.UserName });
    }

    [HttpPut("{id:int}"), RequireScreen("saveSystemUser")]
    public async Task<IActionResult> Update(int id, UserInput input, CancellationToken ct)
    {
        input.Id = id;
        await users.UpdateAsync(input, access.UserId, ct);
        return NoContent();
    }

    [HttpDelete("{id:int}"), RequireScreen("deleteSystemUsers")]
    public async Task<IActionResult> Delete(int id, CancellationToken ct)
    {
        await users.DeleteAsync(id, access.UserId, ct);
        return NoContent();
    }

    /// <summary>Ganti password user yang sedang login.</summary>
    [HttpPost("me/password")]
    public async Task<IActionResult> ChangePassword(ChangePasswordRequest request, CancellationToken ct)
    {
        if (access.UserId is not int userId) return Unauthorized();
        await users.ChangePasswordAsync(userId, request.CurrentPassword, request.NewPassword, ct);
        return NoContent();
    }
}
