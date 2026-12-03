using Microsoft.EntityFrameworkCore;
using OrangeHRM.Core.Models;
using OrangeHRM.Core.Security;
using OrangeHRM.Data;
using OrangeHRM.Entities;

namespace OrangeHRM.Core.Services;

public interface IAuthService
{
    /// <summary>Validasi username/password terhadap ohrm_user. Null bila gagal.</summary>
    Task<AuthenticatedUser?> ValidateAsync(string userName, string password, CancellationToken ct = default);

    /// <summary>
    /// Muat ulang status &amp; role user yang sudah login (tanpa password). Null bila user sudah
    /// dihapus, dinonaktifkan, atau employee-nya diterminasi — sesi harus diakhiri.
    /// </summary>
    Task<AuthenticatedUser?> RefreshAsync(int userId, CancellationToken ct = default);

    /// <summary>Hash password baru (bcrypt cost 12, kompatibel dengan OrangeHRM PHP).</summary>
    string HashPassword(string password);
}

public class AuthService(OrangeHRMContext db, IPermissionService permissions) : IAuthService
{
    public const int BcryptWorkFactor = 12;

    public async Task<AuthenticatedUser?> ValidateAsync(string userName, string password, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(userName) || string.IsNullOrEmpty(password))
            return null;

        var user = await LoadActiveUserAsync(u => u.UserName == userName, ct);
        if (user is null || string.IsNullOrEmpty(user.UserPassword) || !VerifyPassword(password, user.UserPassword))
            return null;
        return await ToAuthenticatedAsync(user, ct);
    }

    public async Task<AuthenticatedUser?> RefreshAsync(int userId, CancellationToken ct = default)
    {
        var user = await LoadActiveUserAsync(u => u.Id == userId, ct);
        return user is null ? null : await ToAuthenticatedAsync(user, ct);
    }

    private async Task<User?> LoadActiveUserAsync(System.Linq.Expressions.Expression<Func<User, bool>> predicate, CancellationToken ct)
    {
        var user = await db.Users
            .AsNoTracking()
            .Include(u => u.UserRole)
            .Include(u => u.Employee)
            .Where(u => !u.Deleted)
            .Where(predicate)
            .FirstOrDefaultAsync(ct);

        if (user is null || !user.Status) return null;
        if (user.Employee is { PurgedAt: not null } or { TerminationId: not null }) return null;
        return user;
    }

    private async Task<AuthenticatedUser> ToAuthenticatedAsync(User user, CancellationToken ct)
    {
        var display = user.Employee?.FullName;
        var assignedRole = user.UserRole?.Name ?? Roles.Ess;
        var roles = await permissions.GetEffectiveRolesAsync(assignedRole, user.EmpNumber, ct);
        return new AuthenticatedUser(
            user.Id,
            user.UserName!,
            assignedRole,
            user.EmpNumber,
            string.IsNullOrWhiteSpace(display) ? user.UserName! : display,
            roles);
    }

    public string HashPassword(string password) => BCrypt.Net.BCrypt.HashPassword(password, BcryptWorkFactor);

    /// <summary>PHP password_hash() menghasilkan prefix $2y$; BCrypt.Net mendukung $2a/$2b/$2x/$2y.</summary>
    public static bool VerifyPassword(string password, string hash)
    {
        try
        {
            return BCrypt.Net.BCrypt.Verify(password, hash);
        }
        catch (Exception ex) when (ex is BCrypt.Net.SaltParseException or ArgumentException)
        {
            return false; // hash bukan format bcrypt
        }
    }
}
