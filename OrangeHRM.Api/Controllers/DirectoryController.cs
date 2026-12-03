using Microsoft.AspNetCore.Mvc;
using OrangeHRM.Core.Security;
using OrangeHRM.Core.Services;

namespace OrangeHRM.Api.Controllers;

[ApiController]
[Route("api/directory")]
[RequireScreen("viewDirectory")]
public class DirectoryController(IDirectoryService directory, IEmployeeFileService files) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> Search(string? name, int? jobTitleId, int? locationId, int page = 1, int pageSize = 24, CancellationToken ct = default)
    {
        var (items, total) = await directory.SearchAsync(name, jobTitleId, locationId, page, pageSize, ct);
        return Ok(new { total, page, items });
    }

    [HttpGet("{empNumber:int}/photo")]
    public async Task<IActionResult> Photo(int empNumber, CancellationToken ct)
    {
        if (!await directory.IsListedAsync(empNumber, ct)) return NotFound();
        var p = await files.GetPhotoAsync(empNumber, ct);
        return p is null ? NotFound() : File(p.Content, p.ContentType);
    }
}
