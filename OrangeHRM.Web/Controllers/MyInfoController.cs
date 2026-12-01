using Microsoft.AspNetCore.Mvc;
using OrangeHRM.Core.Services;
using OrangeHRM.Web.Infrastructure;

namespace OrangeHRM.Web.Controllers;

/// <summary>Data pribadi user yang sedang login (semua role).</summary>
public class MyInfoController(IEmployeeService employees) : Controller
{
    public async Task<IActionResult> Index(CancellationToken ct)
    {
        var empNumber = User.GetEmpNumber();
        if (empNumber is null) return View("NoEmployee");
        var emp = await employees.GetByIdAsync(empNumber.Value, ct);
        return emp is null ? NotFound() : View("~/Views/Employee/Details.cshtml", emp);
    }
}
