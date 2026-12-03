using System.Diagnostics;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using OrangeHRM.Core.Security;
using OrangeHRM.Core.Services;
using OrangeHRM.Web.Models;

namespace OrangeHRM.Web.Controllers;

public class HomeController(IDashboardWidgets widgets, UserAccess access) : Controller
{
    public async Task<IActionResult> Index(CancellationToken ct) => View(await widgets.BuildAsync(access, ct));

    [AllowAnonymous]
    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public IActionResult Error() =>
        View(new ErrorViewModel { RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier });
}
