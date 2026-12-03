using Microsoft.AspNetCore.Mvc;
using OrangeHRM.Core.Security;
using OrangeHRM.Core.Services;
using OrangeHRM.Web.Infrastructure;
using OrangeHRM.Web.Models;

namespace OrangeHRM.Web.Controllers;

public class AttendanceController(IAttendanceService attendance, UserAccess access) : Controller
{
    /// <summary>all = true: data employee lain (Admin semua, Supervisor bawahannya).</summary>
    [RequireScreen("viewMyAttendanceRecord", "viewAttendanceRecord")]
    public async Task<IActionResult> Index(DateTime? from, DateTime? to, bool all, CancellationToken ct)
    {
        var canEmployee = await access.CanAsync("viewAttendanceRecord");
        var canMy = await access.CanAsync("viewMyAttendanceRecord") && access.EmpNumber is not null;
        var showAll = (all && canEmployee) || !canMy;
        if (!showAll && access.EmpNumber is null) return View("NoEmployee");

        ViewBag.CanEmployee = canEmployee;
        ViewBag.CanPunch = await access.CanAsync("punchIn") && access.EmpNumber is not null;

        var vm = new AttendanceViewModel
        {
            From = (from ?? DateTime.Today.AddDays(-6)).Date,
            To = (to ?? DateTime.Today).Date,
            ShowAll = showAll,
        };
        if (access.EmpNumber is int me) vm.Latest = await attendance.GetLatestRecordAsync(me, ct);

        IReadOnlyCollection<int>? scope = showAll ? await access.VisibleEmployeesAsync(includeSelf: true) : new[] { access.EmpNumber!.Value };
        vm.Records = await attendance.GetRecordsAsync(scope, vm.From, vm.To, ct);
        return View(vm);
    }

    // URL lama (PunchIn/PunchOut) diarahkan ke halaman Index yang menampilkan form sesuai status.
    [HttpGet] public IActionResult PunchIn() => RedirectToAction(nameof(Index));
    [HttpGet] public IActionResult PunchOut() => RedirectToAction(nameof(Index));

    [HttpPost, ValidateAntiForgeryToken, RequireScreen("punchIn")]
    public async Task<IActionResult> PunchIn(string? note, CancellationToken ct)
    {
        if (access.EmpNumber is not int empNumber) return View("NoEmployee");
        var rec = await attendance.PunchInAsync(empNumber, note, ct);
        TempData[Alerts.Success] = $"Punch in tercatat pukul {rec.PunchInUserTime:HH:mm}.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost, ValidateAntiForgeryToken, RequireScreen("punchIn", "punchOut")]
    public async Task<IActionResult> PunchOut(string? note, CancellationToken ct)
    {
        if (access.EmpNumber is not int empNumber) return View("NoEmployee");
        var rec = await attendance.PunchOutAsync(empNumber, note, ct);
        TempData[Alerts.Success] = $"Punch out tercatat pukul {rec.PunchOutUserTime:HH:mm}.";
        return RedirectToAction(nameof(Index));
    }
}
