using Microsoft.AspNetCore.Mvc;
using OrangeHRM.Core.Services;
using OrangeHRM.Web.Infrastructure;
using OrangeHRM.Web.Models;

namespace OrangeHRM.Web.Controllers;

public class AttendanceController(IAttendanceService attendance) : Controller
{
    public async Task<IActionResult> Index(DateTime? from, DateTime? to, bool all, CancellationToken ct)
    {
        var empNumber = User.GetEmpNumber();
        var showAll = all && User.IsAdmin();
        if (empNumber is null && !showAll) return View("NoEmployee");

        var vm = new AttendanceViewModel
        {
            From = (from ?? DateTime.Today.AddDays(-6)).Date,
            To = (to ?? DateTime.Today).Date,
            ShowAll = showAll,
        };
        if (empNumber.HasValue) vm.Latest = await attendance.GetLatestRecordAsync(empNumber.Value, ct);
        vm.Records = await attendance.GetRecordsAsync(showAll ? null : empNumber, vm.From, vm.To, ct);
        return View(vm);
    }

    // URL lama (PunchIn/PunchOut) diarahkan ke halaman Index yang menampilkan form sesuai status.
    [HttpGet] public IActionResult PunchIn() => RedirectToAction(nameof(Index));
    [HttpGet] public IActionResult PunchOut() => RedirectToAction(nameof(Index));

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> PunchIn(string? note, CancellationToken ct)
    {
        var empNumber = User.GetEmpNumber();
        if (empNumber is null) return View("NoEmployee");
        var rec = await attendance.PunchInAsync(empNumber.Value, note, ct);
        TempData[Alerts.Success] = $"Punch in tercatat pukul {rec.PunchInUserTime:HH:mm}.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> PunchOut(string? note, CancellationToken ct)
    {
        var empNumber = User.GetEmpNumber();
        if (empNumber is null) return View("NoEmployee");
        var rec = await attendance.PunchOutAsync(empNumber.Value, note, ct);
        TempData[Alerts.Success] = $"Punch out tercatat pukul {rec.PunchOutUserTime:HH:mm}.";
        return RedirectToAction(nameof(Index));
    }
}
