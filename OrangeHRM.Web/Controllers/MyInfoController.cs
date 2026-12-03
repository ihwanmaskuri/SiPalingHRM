using Microsoft.AspNetCore.Mvc;
using OrangeHRM.Core.Security;
using OrangeHRM.Core.Services;
using OrangeHRM.Web.Infrastructure;

namespace OrangeHRM.Web.Controllers;

/// <summary>Data pribadi user yang sedang login.</summary>
[RequireScreen("viewMyDetails")]
public class MyInfoController(IEmployeeService employees, UserAccess access) : Controller
{
    public async Task<IActionResult> Index(CancellationToken ct)
    {
        if (access.EmpNumber is not int empNumber) return View("NoEmployee");
        var emp = await employees.GetByIdAsync(empNumber, ct);
        if (emp is null) return NotFound();

        ViewBag.CanEdit = (await access.DataGroupAsync("personal_information", empNumber)).Update && await access.CanAsync("viewPersonalDetails");
        ViewBag.CanDelete = false;
        ViewBag.CanSalary = false;
        ViewBag.ShowBackToList = false;
        return View("~/Views/Employee/Details.cshtml", emp);
    }
}
