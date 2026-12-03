using Microsoft.AspNetCore.Mvc;
using OrangeHRM.Core.Security;
using OrangeHRM.Core.Services;

namespace OrangeHRM.Api.Controllers;

/// <summary>Widget dashboard sesuai hak akses user (widget tanpa akses bernilai null).</summary>
[ApiController]
[Route("api/dashboard")]
public class DashboardController(IDashboardWidgets widgets, UserAccess access) : ControllerBase
{
    [HttpGet]
    public Task<DashboardData> Get(CancellationToken ct) => widgets.BuildAsync(access, ct);
}
