using Microsoft.EntityFrameworkCore;
using OrangeHRM.Core.Models;
using OrangeHRM.Data;

namespace OrangeHRM.Core.Services;

public interface IAuthService
{
    /// <summary>Validasi username/password terhadap ohrm_user. Null bila gagal.</summary>
    Task<AuthenticatedUser?> ValidateAsync(string userName, string password, CancellationToken ct = default);

    /// <summary>Hash password baru (bcrypt cost 12, kompatibel dengan OrangeHRM PHP).</summary>
    string HashPassword(string password);
}

public class AuthService(OrangeHRMContext db) : IAuthService
{
    public const int BcryptWorkFactor = 12;

    public async Task<AuthenticatedUser?> ValidateAsync(string userName, string password, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(userName) || string.IsNullOrEmpty(password))
            return null;

        var user = await db.Users
            .AsNoTracking()
            .Include(u => u.UserRole)
            .Include(u => u.Employee)
            .Where(u => u.UserName == userName && !u.Deleted)
            .FirstOrDefaultAsync(ct);

        if (user is null || !user.Status || string.IsNullOrEmpty(user.UserPassword))
            return null;
        if (user.Employee is { PurgedAt: not null } or { TerminationId: not null })
            return null;
        if (!VerifyPassword(password, user.UserPassword))
            return null;

        var display = user.Employee?.FullName;
        return new AuthenticatedUser(
            user.Id,
            user.UserName!,
            user.UserRole?.Name ?? "ESS",
            user.EmpNumber,
            string.IsNullOrWhiteSpace(display) ? user.UserName! : display);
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
