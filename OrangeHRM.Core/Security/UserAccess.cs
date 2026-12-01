using System.Security.Claims;
using Microsoft.AspNetCore.Http;

namespace OrangeHRM.Core.Security;

/// <summary>
/// Hak akses user yang sedang login untuk satu request (dipakai controller, view/menu Web dan API).
/// Sumber data: role efektif di claim + ohrm_user_role_screen / ohrm_user_role_data_group.
/// </summary>
public class UserAccess(IHttpContextAccessor http, IPermissionService permissions)
{
    private IReadOnlyDictionary<string, CrudPermission>? _screens;
    private IReadOnlyList<int>? _subordinates;

    private ClaimsPrincipal User => http.HttpContext?.User ?? new ClaimsPrincipal();

    /// <summary>Nama claim emp_number (sama untuk cookie Web dan JWT API).</summary>
    public const string EmpNumberClaim = "emp_number";

    public IReadOnlyList<string> Roles => User.FindAll(ClaimTypes.Role).Select(c => c.Value).ToList();
    public int? EmpNumber => int.TryParse(User.FindFirstValue(EmpNumberClaim), out var n) ? n : null;
    public int? UserId => int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var n) ? n : null;
    public bool IsAdmin => User.IsInRole(Security.Roles.Admin);
    public bool IsSupervisor => User.IsInRole(Security.Roles.Supervisor);

    public async Task<bool> CanAsync(string actionUrl, ScreenAccess access = ScreenAccess.Read)
    {
        _screens ??= await permissions.GetScreenPermissionsAsync(Roles);
        return _screens.TryGetValue(actionUrl, out var p) && p.Allows(access);
    }

    public async Task<bool> CanAnyAsync(params string[] actionUrls)
    {
        foreach (var u in actionUrls)
            if (await CanAsync(u)) return true;
        return false;
    }

    /// <summary>Hak akses data group terhadap data milik employee tertentu (self bila milik sendiri).</summary>
    public Task<CrudPermission> DataGroupAsync(string dataGroup, int? targetEmpNumber) =>
        permissions.GetDataGroupPermissionAsync(Roles, dataGroup, self: targetEmpNumber.HasValue && targetEmpNumber == EmpNumber);

    public async Task<IReadOnlyList<int>> SubordinatesAsync()
    {
        if (_subordinates is null)
            _subordinates = EmpNumber is int e && IsSupervisor ? await permissions.GetSubordinatesAsync(e) : Array.Empty<int>();
        return _subordinates;
    }

    /// <summary>
    /// Employee yang boleh dilihat untuk data "orang lain": null = semua (Admin);
    /// Supervisor = bawahannya (+ diri sendiri bila includeSelf); lainnya = diri sendiri saja.
    /// </summary>
    public async Task<IReadOnlyCollection<int>?> VisibleEmployeesAsync(bool includeSelf)
    {
        if (IsAdmin) return null;
        var list = new List<int>(await SubordinatesAsync());
        if (includeSelf && EmpNumber is int e) list.Add(e);
        return list;
    }

    /// <summary>Boleh mengelola data employee lain (Admin, atau Supervisor dari employee tsb).</summary>
    public async Task<bool> ManagesAsync(int empNumber) =>
        IsAdmin || (await SubordinatesAsync()).Contains(empNumber);
}
