using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using OrangeHRM.Core;
using OrangeHRM.Core.Security;
using OrangeHRM.Core.Services;
using OrangeHRM.Entities;
using OrangeHRM.Web.Infrastructure;

namespace OrangeHRM.Web.Controllers;

public class LocationController(IOrganizationService org, UserAccess access) : Controller
{
    [RequireScreen("viewLocations")]
    public async Task<IActionResult> Index(string? name, string? city, string? countryCode, CancellationToken ct)
    {
        ViewBag.Name = name;
        ViewBag.City = city;
        ViewBag.Countries = new SelectList(await org.GetCountriesAsync(ct), nameof(Country.Code), nameof(Country.DisplayName), countryCode);
        ViewBag.CanSave = await access.CanAsync("saveLocation");
        ViewBag.CanDelete = await access.CanAsync("viewLocations", ScreenAccess.Delete);
        return View(await org.GetLocationsAsync(name, city, countryCode, ct));
    }

    [RequireScreen("saveLocation")]
    public async Task<IActionResult> Edit(int? id, CancellationToken ct)
    {
        var loc = id is int i ? await org.GetLocationAsync(i, ct) : new Location { CountryCode = "ID" };
        if (loc is null) return NotFound();
        await LoadCountriesAsync(loc.CountryCode, ct);
        return View(loc);
    }

    [HttpPost, ValidateAntiForgeryToken, RequireScreen("saveLocation")]
    public async Task<IActionResult> Edit(Location input, CancellationToken ct)
    {
        if (ModelState.IsValid)
        {
            try
            {
                var saved = await org.SaveLocationAsync(input, ct);
                TempData[Alerts.Success] = $"Lokasi '{saved.Name}' disimpan.";
                return RedirectToAction(nameof(Index));
            }
            catch (BusinessRuleException ex)
            {
                ModelState.AddModelError(string.Empty, ex.Message);
            }
        }
        await LoadCountriesAsync(input.CountryCode, ct);
        return View(input);
    }

    [HttpPost, ValidateAntiForgeryToken, RequireScreen(ScreenAccess.Delete, "viewLocations")]
    public async Task<IActionResult> Delete(int id, CancellationToken ct)
    {
        if (!await org.DeleteLocationAsync(id, ct)) return NotFound();
        TempData[Alerts.Success] = "Lokasi dihapus.";
        return RedirectToAction(nameof(Index));
    }

    private async Task LoadCountriesAsync(string? selected, CancellationToken ct)
    {
        ViewBag.Countries = new SelectList(await org.GetCountriesAsync(ct), nameof(Country.Code), nameof(Country.DisplayName), selected);
        ViewBag.Provinces = selected is null ? null
            : new SelectList(await org.GetProvincesAsync(selected, ct), nameof(Province.Name), nameof(Province.Name));
    }
}
