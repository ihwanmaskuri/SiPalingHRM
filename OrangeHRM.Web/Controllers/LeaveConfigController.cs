using Microsoft.AspNetCore.Mvc;
using OrangeHRM.Core.Security;
using OrangeHRM.Core.Services;
using OrangeHRM.Entities;
using OrangeHRM.Web.Infrastructure;

namespace OrangeHRM.Web.Controllers;

/// <summary>Leave → Configure: Leave Period, Work Week, Holidays.</summary>
public class LeaveConfigController(ILeavePeriodService periods, ILeaveConfigService config, UserAccess access) : Controller
{
    [RequireScreen("defineLeavePeriod")]
    public async Task<IActionResult> Period(CancellationToken ct)
    {
        var (m, d, defined) = await periods.GetStartAsync(ct);
        ViewBag.Month = m;
        ViewBag.Day = d;
        ViewBag.Defined = defined;
        ViewBag.Current = await periods.GetPeriodAsync(DateTime.Today, ct);
        return View();
    }

    [HttpPost, ValidateAntiForgeryToken, RequireScreen("defineLeavePeriod")]
    public async Task<IActionResult> Period(int month, int day, CancellationToken ct)
    {
        await periods.DefineAsync(month, day, ct);
        TempData[Alerts.Success] = "Leave period disimpan.";
        return RedirectToAction(nameof(Period));
    }

    [RequireScreen("defineWorkWeek")]
    public async Task<IActionResult> WorkWeek(CancellationToken ct) => View(await config.GetWorkWeekAsync(ct));

    [HttpPost, ValidateAntiForgeryToken, RequireScreen("defineWorkWeek")]
    public async Task<IActionResult> WorkWeek(WorkWeek input, CancellationToken ct)
    {
        await config.SaveWorkWeekAsync(input, ct);
        TempData[Alerts.Success] = "Work week disimpan.";
        return RedirectToAction(nameof(WorkWeek));
    }

    [RequireScreen("viewHolidayList")]
    public async Task<IActionResult> Holidays(DateTime? from, DateTime? to, long? edit, CancellationToken ct)
    {
        var period = await periods.GetPeriodAsync(DateTime.Today, ct);
        var f = (from ?? period.Start).Date;
        var t = (to ?? period.End).Date;
        ViewBag.From = f;
        ViewBag.To = t;
        ViewBag.Edit = (edit is long id ? await config.GetHolidayAsync(id, ct) : null) ?? new Holiday { Date = DateTime.Today, Length = 0 };
        ViewBag.CanSave = await access.CanAnyAsync("saveHolidays", "defineHoliday");
        ViewBag.CanDelete = await access.CanAsync("deleteHoliday");
        return View(await config.GetHolidaysAsync(f, t, ct));
    }

    [HttpPost, ValidateAntiForgeryToken, RequireScreen("saveHolidays", "defineHoliday")]
    public async Task<IActionResult> SaveHoliday(long id, string name, DateTime date, bool recurring, long length, CancellationToken ct)
    {
        var h = await config.SaveHolidayAsync(id, name, date, recurring, length, ct);
        TempData[Alerts.Success] = $"Hari libur '{h.Description}' disimpan.";
        return RedirectToAction(nameof(Holidays));
    }

    [HttpPost, ValidateAntiForgeryToken, RequireScreen("deleteHoliday")]
    public async Task<IActionResult> DeleteHoliday(long id, CancellationToken ct)
    {
        if (!await config.DeleteHolidayAsync(id, ct)) return NotFound();
        TempData[Alerts.Success] = "Hari libur dihapus.";
        return RedirectToAction(nameof(Holidays));
    }
}
