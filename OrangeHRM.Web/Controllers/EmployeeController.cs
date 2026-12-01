using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using OrangeHRM.Core;
using OrangeHRM.Core.Services;
using OrangeHRM.Entities;
using OrangeHRM.Web.Infrastructure;

namespace OrangeHRM.Web.Controllers;

[Authorize(Roles = AppClaims.AdminRole)]
public class EmployeeController(IEmployeeService employees, IAdminService admin) : Controller
{
    public async Task<IActionResult> Index(string? search, bool includePast, CancellationToken ct)
    {
        ViewBag.Search = search;
        ViewBag.IncludePast = includePast;
        return View(await employees.GetAllAsync(search, includePast, ct));
    }

    public async Task<IActionResult> Details(int id, CancellationToken ct)
    {
        var emp = await employees.GetByIdAsync(id, ct);
        return emp is null ? NotFound() : View(emp);
    }

    public async Task<IActionResult> Create(CancellationToken ct)
    {
        await LoadLookupsAsync(null, ct);
        return View("Edit", new Employee { JoinedDate = DateTime.Today });
    }

    [HttpPost, ValidateAntiForgeryToken]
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
        await LoadLookupsAsync(employee, ct);
        return View("Edit", employee);
    }

    public async Task<IActionResult> Edit(int id, CancellationToken ct)
    {
        var emp = await employees.GetByIdAsync(id, ct);
        if (emp is null) return NotFound();
        await LoadLookupsAsync(emp, ct);
        return View(emp);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int id, Employee employee, CancellationToken ct)
    {
        if (id != employee.EmpNumber) return BadRequest();
        if (ModelState.IsValid)
        {
            try
            {
                if (!await employees.UpdateAsync(employee, ct)) return NotFound();
                TempData[Alerts.Success] = "Data employee berhasil disimpan.";
                return RedirectToAction(nameof(Details), new { id });
            }
            catch (BusinessRuleException ex)
            {
                ModelState.AddModelError(string.Empty, ex.Message);
            }
        }
        await LoadLookupsAsync(employee, ct);
        return View(employee);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(int id, CancellationToken ct)
    {
        if (!await employees.DeleteAsync(id, ct)) return NotFound();
        TempData[Alerts.Success] = "Employee berhasil dihapus.";
        return RedirectToAction(nameof(Index));
    }

    private async Task LoadLookupsAsync(Employee? emp, CancellationToken ct)
    {
        ViewBag.JobTitles = new SelectList(await admin.GetActiveJobTitlesAsync(ct), nameof(JobTitle.Id), nameof(JobTitle.Title), emp?.JobTitleId);
        ViewBag.Subunits = new SelectList(await admin.GetAllSubunitsAsync(ct), nameof(Subunit.Id), nameof(Subunit.Name), emp?.SubunitId);
    }
}
