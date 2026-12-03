using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using OrangeHRM.Core.Security;
using OrangeHRM.Core.Services;
using OrangeHRM.Entities;
using OrangeHRM.Web.Infrastructure;
using OrangeHRM.Web.Models;

namespace OrangeHRM.Web.Controllers;

/// <summary>
/// Attendance: punch in/out, records, edit/hapus (sesuai Attendance Configuration),
/// Employee Punch In/Out (proxy), konfigurasi dan Attendance Total Summary Report.
/// </summary>
public class AttendanceController(IAttendanceService attendance, IAttendanceConfigService config, IEmployeeService employees,
    IAdminService admin, IOrganizationService org, ILookupService<EmploymentStatus> statuses, UserAccess access) : Controller
{
    /// <summary>all = true: data employee lain (Admin semua, Supervisor bawahannya).</summary>
    [RequireScreen("viewMyAttendanceRecord", "viewAttendanceRecord")]
    public async Task<IActionResult> Index(DateTime? from, DateTime? to, bool all, int? empNumber, CancellationToken ct)
    {
        var canEmployee = await access.CanAsync("viewAttendanceRecord");
        var canMy = await access.CanAsync("viewMyAttendanceRecord") && access.EmpNumber is not null;
        var showAll = (all && canEmployee) || !canMy;
        if (!showAll && access.EmpNumber is null) return View("NoEmployee");

        var cfg = await config.GetAsync(ct);
        ViewBag.CanEmployee = canEmployee;
        ViewBag.CanPunch = await access.CanAsync("punchIn") && access.EmpNumber is not null;
        ViewBag.CanChangeTime = cfg.UserCanChangeCurrentTime;

        var vm = new AttendanceViewModel
        {
            From = (from ?? DateTime.Today.AddDays(-6)).Date,
            To = (to ?? DateTime.Today).Date,
            ShowAll = showAll,
        };
        if (access.EmpNumber is int me) vm.Latest = await attendance.GetLatestRecordAsync(me, ct);

        IReadOnlyCollection<int>? scope = showAll ? await access.VisibleEmployeesAsync(includeSelf: true) : new[] { access.EmpNumber!.Value };
        if (showAll && empNumber is int only)
        {
            if (only != access.EmpNumber && !await access.ManagesAsync(only)) return Forbid();
            scope = new[] { only };
        }
        vm.Records = await attendance.GetRecordsAsync(scope, vm.From, vm.To, ct);

        var editable = new HashSet<int>();
        foreach (var emp in vm.Records.Select(r => r.EmpNumber).Distinct())
            if (await CanModifyAsync(emp, cfg)) editable.Add(emp);
        ViewBag.Editable = editable;
        ViewBag.EmpNumber = empNumber;
        if (showAll) ViewBag.Employees = await EmployeeListAsync(empNumber, ct);
        return View(vm);
    }

    // URL lama (PunchIn/PunchOut) diarahkan ke halaman Index yang menampilkan form sesuai status.
    [HttpGet] public IActionResult PunchIn() => RedirectToAction(nameof(Index));
    [HttpGet] public IActionResult PunchOut() => RedirectToAction(nameof(Index));

    [HttpPost, ValidateAntiForgeryToken, RequireScreen("punchIn")]
    public async Task<IActionResult> PunchIn(string? note, DateTime? at, CancellationToken ct)
    {
        if (access.EmpNumber is not int empNumber) return View("NoEmployee");
        if (at is not null && !(await config.GetAsync(ct)).UserCanChangeCurrentTime) at = null;
        var rec = await attendance.PunchInAsync(empNumber, note, at, ct);
        TempData[Alerts.Success] = $"Punch in tercatat pukul {rec.PunchInUserTime:HH:mm}.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost, ValidateAntiForgeryToken, RequireScreen("punchIn", "punchOut")]
    public async Task<IActionResult> PunchOut(string? note, DateTime? at, CancellationToken ct)
    {
        if (access.EmpNumber is not int empNumber) return View("NoEmployee");
        if (at is not null && !(await config.GetAsync(ct)).UserCanChangeCurrentTime) at = null;
        var rec = await attendance.PunchOutAsync(empNumber, note, at, ct);
        TempData[Alerts.Success] = $"Punch out tercatat pukul {rec.PunchOutUserTime:HH:mm}.";
        return RedirectToAction(nameof(Index));
    }

    // ------------------------------------------------------------------ edit / delete

    [RequireScreen("editAttendanceRecord", "editEmployeeAttendanceRecord")]
    public async Task<IActionResult> Edit(long id, CancellationToken ct)
    {
        var rec = await attendance.GetRecordAsync(id, ct);
        if (rec is null) return NotFound();
        if (!await CanModifyAsync((int)rec.EmpNumber, await config.GetAsync(ct))) return Forbid();
        ViewBag.EmployeeName = (await employees.GetByIdAsync((int)rec.EmpNumber, ct))?.FullName;
        return View(rec);
    }

    [HttpPost, ValidateAntiForgeryToken, RequireScreen("editAttendanceRecord", "editEmployeeAttendanceRecord")]
    public async Task<IActionResult> Edit(long id, DateTime punchIn, string? punchInNote, DateTime? punchOut, string? punchOutNote, CancellationToken ct)
    {
        var rec = await attendance.GetRecordAsync(id, ct);
        if (rec is null) return NotFound();
        if (!await CanModifyAsync((int)rec.EmpNumber, await config.GetAsync(ct))) return Forbid();
        await attendance.UpdateRecordAsync(id, punchIn, punchInNote, punchOut, punchOutNote, ct);
        TempData[Alerts.Success] = "Record attendance diperbarui.";
        return BackToList(rec);
    }

    [HttpPost, ValidateAntiForgeryToken, RequireScreen("editAttendanceRecord", "editEmployeeAttendanceRecord")]
    public async Task<IActionResult> Delete(List<long> ids, CancellationToken ct)
    {
        var cfg = await config.GetAsync(ct);
        var allowed = new List<long>();
        foreach (var id in ids.Distinct())
        {
            var rec = await attendance.GetRecordAsync(id, ct);
            if (rec is null) continue;
            if (!await CanModifyAsync((int)rec.EmpNumber, cfg)) return Forbid();
            allowed.Add(id);
        }
        var n = await attendance.DeleteRecordsAsync(allowed, ct);
        TempData[Alerts.Success] = $"{n} record attendance dihapus.";
        var referer = Request.Headers.Referer.ToString();
        return Url.IsLocalUrl(referer) || referer.StartsWith($"{Request.Scheme}://{Request.Host}")
            ? Redirect(referer) : RedirectToAction(nameof(Index));
    }

    // ------------------------------------------------------------------ Employee Punch In/Out (proxy)

    [RequireScreen("proxyPunchInPunchOut")]
    public async Task<IActionResult> Proxy(int? empNumber, CancellationToken ct)
    {
        var cfg = await config.GetAsync(ct);
        if (!access.IsAdmin && !cfg.SupervisorCanModify)
        {
            TempData[Alerts.Error] = "Supervisor belum diizinkan menambah record attendance bawahan (lihat Attendance → Configuration).";
            return RedirectToAction(nameof(Index));
        }
        ViewBag.Employees = await EmployeeListAsync(empNumber, ct, includeSelf: false);
        if (empNumber is int emp)
        {
            if (!await CanProxyAsync(emp, cfg)) return Forbid();
            ViewBag.Latest = await attendance.GetLatestRecordAsync(emp, ct);
            ViewBag.EmployeeName = (await employees.GetByIdAsync(emp, ct))?.FullName;
        }
        ViewBag.EmpNumber = empNumber;
        return View();
    }

    [HttpPost, ValidateAntiForgeryToken, RequireScreen("proxyPunchInPunchOut")]
    public async Task<IActionResult> Proxy(int empNumber, string act, DateTime at, string? note, CancellationToken ct)
    {
        if (!await CanProxyAsync(empNumber, await config.GetAsync(ct))) return Forbid();
        var rec = act == "out"
            ? await attendance.PunchOutAsync(empNumber, note, at, ct)
            : await attendance.PunchInAsync(empNumber, note, at, ct);
        TempData[Alerts.Success] = act == "out" ? $"Punch out tercatat {rec.PunchOutUserTime:dd-MM HH:mm}." : $"Punch in tercatat {rec.PunchInUserTime:dd-MM HH:mm}.";
        return RedirectToAction(nameof(Proxy), new { empNumber });
    }

    // ------------------------------------------------------------------ configuration

    [RequireScreen("configure")]
    public async Task<IActionResult> Configuration(CancellationToken ct) => View(await config.GetAsync(ct));

    [HttpPost, ValidateAntiForgeryToken, RequireScreen(ScreenAccess.Update, "configure")]
    public async Task<IActionResult> Configuration(bool userCanChangeCurrentTime, bool userCanModify, bool supervisorCanModify, CancellationToken ct)
    {
        await config.SaveAsync(new AttendanceConfig(userCanChangeCurrentTime, userCanModify, supervisorCanModify), ct);
        TempData[Alerts.Success] = "Konfigurasi attendance disimpan.";
        return RedirectToAction(nameof(Configuration));
    }

    // ------------------------------------------------------------------ Attendance Total Summary Report

    [RequireScreen("displayAttendanceSummaryReportCriteria", "displayAttendanceSummaryReport")]
    public async Task<IActionResult> Summary(AttendanceSummaryFilter filter, bool run, bool export, CancellationToken ct)
    {
        List<AttendanceTotalRow>? rows = null;
        if (run || export)
        {
            var scope = await access.VisibleEmployeesAsync(includeSelf: false);
            if (filter.EmpNumber is int emp && !await access.ManagesAsync(emp)) return Forbid();
            rows = await attendance.SummaryAsync(filter, scope, ct);
            if (export)
                return File(CsvExport.Build(new[] { "Employee Name", "Job Title", "Sub Unit", "Total Duration (Hours)" },
                        rows.Select(r => new[] { r.EmployeeName + (r.Past ? " (Past Employee)" : ""), r.JobTitle, r.Subunit,
                            r.TotalHours.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture) })),
                    "text/csv", $"attendance_summary_{DateTime.Today:yyyyMMdd}.csv");
        }
        ViewBag.Filter = filter;
        ViewBag.Employees = await EmployeeListAsync(filter.EmpNumber, ct, includeSelf: false, includePast: true);
        ViewBag.JobTitles = new SelectList(await admin.GetActiveJobTitlesAsync(ct), nameof(JobTitle.Id), nameof(JobTitle.Title), filter.JobTitleId);
        ViewBag.Subunits = new SelectList((await org.GetSubunitTreeAsync(ct)).Select(n => new { n.Id, Name = new string(' ', n.Level * 3) + n.Name }), "Id", "Name", filter.SubunitId);
        ViewBag.Statuses = new SelectList(await statuses.GetAllAsync(ct), "Id", "Name", filter.EmploymentStatusId);
        return View(rows);
    }

    // ------------------------------------------------------------------ helpers

    /// <summary>Admin: semua; diri sendiri: bila "Employee can edit/delete own records"; bawahan: bila "Supervisor can add/edit/delete".</summary>
    private async Task<bool> CanModifyAsync(int empNumber, AttendanceConfig cfg)
    {
        if (access.IsAdmin) return true;
        if (empNumber == access.EmpNumber) return cfg.UserCanModify && await access.CanAsync("editAttendanceRecord");
        return cfg.SupervisorCanModify && await access.CanAsync("editEmployeeAttendanceRecord") && await access.ManagesAsync(empNumber);
    }

    private async Task<bool> CanProxyAsync(int empNumber, AttendanceConfig cfg) =>
        empNumber != access.EmpNumber && await access.ManagesAsync(empNumber) && (access.IsAdmin || cfg.SupervisorCanModify);

    private async Task<SelectList> EmployeeListAsync(int? selected, CancellationToken ct, bool includeSelf = true, bool includePast = false) =>
        new((await employees.GetAllAsync(includePast: includePast, ct: ct, onlyEmpNumbers: await access.VisibleEmployeesAsync(includeSelf)))
            .Select(x => new { x.EmpNumber, Name = $"{x.FullName} ({x.EmployeeId})" }), "EmpNumber", "Name", selected);

    private IActionResult BackToList(AttendanceRecord rec)
    {
        var day = rec.PunchInUserTime?.Date ?? DateTime.Today;
        var mine = rec.EmpNumber == access.EmpNumber;
        return RedirectToAction(nameof(Index), new { from = day.ToString("yyyy-MM-dd"), to = day.ToString("yyyy-MM-dd"), all = !mine, empNumber = mine ? (int?)null : (int)rec.EmpNumber });
    }
}
