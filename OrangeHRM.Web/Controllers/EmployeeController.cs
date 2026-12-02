using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using OrangeHRM.Core;
using OrangeHRM.Core.Security;
using OrangeHRM.Core.Services;
using OrangeHRM.Entities;
using OrangeHRM.Web.Infrastructure;

namespace OrangeHRM.Web.Controllers;

/// <summary>PIM. Admin: semua employee; Supervisor: bawahannya; ESS: data sendiri lewat My Info.</summary>
public class EmployeeController(IEmployeeService employees, IAdminService admin, ILookupService<Nationality> nationalities,
    UserAccess access) : Controller
{
    [RequireScreen("viewEmployeeList")]
    public async Task<IActionResult> Index(string? search, bool includePast, CancellationToken ct)
    {
        ViewBag.Search = search;
        ViewBag.IncludePast = includePast;
        ViewBag.CanAdd = await access.CanAsync("addEmployee");
        var scope = await access.VisibleEmployeesAsync(includeSelf: false);
        return View(await employees.GetAllAsync(search, includePast, ct, scope));
    }

    [RequireScreen("viewEmployeeList", "viewMyDetails")]
    public async Task<IActionResult> Details(int id, CancellationToken ct)
    {
        if (!await CanViewAsync(id)) return Forbid();
        var emp = await employees.GetByIdAsync(id, ct);
        if (emp is null) return NotFound();
        await SetDetailFlagsAsync(emp.EmpNumber);
        return View(emp);
    }

    [RequireScreen("addEmployee")]
    public async Task<IActionResult> Create(CancellationToken ct)
    {
        await LoadLookupsAsync(null, canEditJob: true, ct);
        return View("Edit", new Employee { JoinedDate = DateTime.Today });
    }

    [HttpPost, ValidateAntiForgeryToken, RequireScreen("addEmployee")]
    public async Task<IActionResult> Create(Employee employee, CancellationToken ct)
    {
        if (ModelState.IsValid)
        {
            try
            {
                var created = await employees.CreateAsync(employee, ct);
                TempData[Alerts.Success] = $"Employee {created.FullName} berhasil ditambahkan.";
                return RedirectToAction(nameof(Details), new { id = created.EmpNumber });
            }
            catch (BusinessRuleException ex)
            {
                ModelState.AddModelError(string.Empty, ex.Message);
            }
        }
        await LoadLookupsAsync(employee, canEditJob: true, ct);
        return View("Edit", employee);
    }

    [RequireScreen("viewPersonalDetails")]
    public async Task<IActionResult> Edit(int id, CancellationToken ct)
    {
        if (!await CanViewAsync(id) || !(await access.DataGroupAsync("personal_information", id)).Update) return Forbid();
        var emp = await employees.GetByIdAsync(id, ct);
        if (emp is null) return NotFound();
        await LoadLookupsAsync(emp, await CanEditJobAsync(id), ct);
        return View(emp);
    }

    [HttpPost, ValidateAntiForgeryToken, RequireScreen("viewPersonalDetails")]
    public async Task<IActionResult> Edit(int id, Employee employee, CancellationToken ct)
    {
        if (id != employee.EmpNumber) return BadRequest();
        if (!await CanViewAsync(id) || !(await access.DataGroupAsync("personal_information", id)).Update) return Forbid();

        var canEditJob = await CanEditJobAsync(id);
        if (ModelState.IsValid)
        {
            try
            {
                if (!await employees.UpdateAsync(employee, ct, canChangeEmployeeId: canEditJob)) return NotFound();
                TempData[Alerts.Success] = "Data employee berhasil disimpan.";
                return id == access.EmpNumber && !access.IsAdmin
                    ? RedirectToAction("Index", "MyInfo")
                    : RedirectToAction(nameof(Details), new { id });
            }
            catch (BusinessRuleException ex)
            {
                ModelState.AddModelError(string.Empty, ex.Message);
            }
        }
        await LoadLookupsAsync(employee, canEditJob, ct);
        return View(employee);
    }

    [HttpPost, ValidateAntiForgeryToken, RequireScreen("deleteEmployees")]
    public async Task<IActionResult> Delete(int id, CancellationToken ct)
    {
        if (id == access.EmpNumber) throw new BusinessRuleException("Anda tidak bisa menghapus data employee Anda sendiri.");
        if (!await employees.DeleteAsync(id, ct)) return NotFound();
        TempData[Alerts.Success] = "Employee berhasil dihapus.";
        return RedirectToAction(nameof(Index));
    }

    private async Task<bool> CanViewAsync(int empNumber) =>
        empNumber == access.EmpNumber || (await access.CanAsync("viewEmployeeList") && await access.ManagesAsync(empNumber));

    private async Task<bool> CanEditJobAsync(int empNumber) => (await access.DataGroupAsync("job_details", empNumber)).Update;

    private async Task SetDetailFlagsAsync(int empNumber)
    {
        ViewBag.CanEdit = (await access.DataGroupAsync("personal_information", empNumber)).Update && await access.CanAsync("viewPersonalDetails");
        ViewBag.CanDelete = empNumber != access.EmpNumber && await access.CanAsync("deleteEmployees");
        ViewBag.CanSalary = (await access.DataGroupAsync("salary_details", empNumber)).Read && await access.CanAsync("viewSalaryList");
        ViewBag.ShowBackToList = await access.CanAsync("viewEmployeeList");
    }

    private async Task LoadLookupsAsync(Employee? emp, bool canEditJob, CancellationToken ct)
    {
        ViewBag.CanEditJob = canEditJob;
        ViewBag.JobTitles = new SelectList(await admin.GetActiveJobTitlesAsync(ct), nameof(JobTitle.Id), nameof(JobTitle.Title), emp?.JobTitleId);
        ViewBag.Subunits = new SelectList(await admin.GetAllSubunitsAsync(ct), nameof(Subunit.Id), nameof(Subunit.Name), emp?.SubunitId);
        ViewBag.Nationalities = new SelectList(await nationalities.GetAllAsync(ct), nameof(Nationality.Id), nameof(Nationality.Name), emp?.NationalityId);
    }
}
