using System.ComponentModel.DataAnnotations;
using Microsoft.EntityFrameworkCore;
using OrangeHRM.Core.Security;
using OrangeHRM.Data;
using OrangeHRM.Entities;

namespace OrangeHRM.Core.Services;

public record UserListItem(int Id, string UserName, string Role, int? EmpNumber, string? EmployeeName, bool Enabled, DateTime? DateEntered);

public class UserInput
{
    public int Id { get; set; }

    [Required, StringLength(40, MinimumLength = 5), Display(Name = "Username")]
    public string UserName { get; set; } = string.Empty;

    [Required, Display(Name = "User Role")]
    public int? UserRoleId { get; set; }

    [Required, Display(Name = "Employee")]
    public int? EmpNumber { get; set; }

    [Display(Name = "Enabled")]
    public bool Enabled { get; set; } = true;

    /// <summary>Wajib untuk user baru; untuk edit diisi hanya bila ingin mengganti password.</summary>
    [DataType(DataType.Password), StringLength(PasswordPolicy.MaxLength)]
    public string? Password { get; set; }

    [DataType(DataType.Password), Display(Name = "Confirm Password"), Compare(nameof(Password), ErrorMessage = "Konfirmasi password tidak sama.")]
    public string? ConfirmPassword { get; set; }
}

public interface IUserService
{
    Task<List<UserListItem>> GetUsersAsync(string? userName = null, int? roleId = null, bool? enabled = null, CancellationToken ct = default);
    Task<UserInput?> GetForEditAsync(int id, CancellationToken ct = default);
    Task<List<UserRole>> GetAssignableRolesAsync(CancellationToken ct = default);
    Task<PasswordPolicy> GetPasswordPolicyAsync(CancellationToken ct = default);

    Task<User> CreateAsync(UserInput input, int? currentUserId, CancellationToken ct = default);
    Task UpdateAsync(UserInput input, int? currentUserId, CancellationToken ct = default);

    /// <summary>Soft delete (deleted = 1). User tidak bisa menghapus dirinya sendiri atau Admin aktif terakhir.</summary>
    Task DeleteAsync(int id, int? currentUserId, CancellationToken ct = default);

    Task ChangePasswordAsync(int userId, string currentPassword, string newPassword, CancellationToken ct = default);
}

public class UserService(OrangeHRMContext db, IAuthService auth) : IUserService
{
    public async Task<List<UserListItem>> GetUsersAsync(string? userName = null, int? roleId = null, bool? enabled = null, CancellationToken ct = default)
    {
        var q = db.Users.AsNoTracking().Include(u => u.UserRole).Include(u => u.Employee).Where(u => !u.Deleted);
        if (!string.IsNullOrWhiteSpace(userName)) q = q.Where(u => u.UserName!.Contains(userName.Trim()));
        if (roleId.HasValue) q = q.Where(u => u.UserRoleId == roleId);
        if (enabled.HasValue) q = q.Where(u => u.Status == enabled.Value);

        var users = await q.OrderBy(u => u.UserName).ToListAsync(ct);
        return users.Select(u => new UserListItem(u.Id, u.UserName ?? "", u.UserRole?.DisplayName ?? "-", u.EmpNumber,
            u.Employee?.FullName, u.Status, u.DateEntered)).ToList();
    }

    public async Task<UserInput?> GetForEditAsync(int id, CancellationToken ct = default)
    {
        var u = await db.Users.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id && !x.Deleted, ct);
        return u is null ? null : new UserInput
        {
            Id = u.Id, UserName = u.UserName ?? "", UserRoleId = u.UserRoleId, EmpNumber = u.EmpNumber, Enabled = u.Status,
        };
    }

    public Task<List<UserRole>> GetAssignableRolesAsync(CancellationToken ct = default) =>
        db.UserRoles.AsNoTracking().Where(r => r.IsAssignable == true).OrderBy(r => r.Name).ToListAsync(ct);

    public Task<PasswordPolicy> GetPasswordPolicyAsync(CancellationToken ct = default) => PasswordPolicy.LoadAsync(db, ct);

    public async Task<User> CreateAsync(UserInput input, int? currentUserId, CancellationToken ct = default)
    {
        await ValidateCommonAsync(input, ct);
        if (string.IsNullOrEmpty(input.Password)) throw new BusinessRuleException("Password wajib diisi untuk user baru.");
        await ValidatePasswordAsync(input.Password, ct);

        var now = DateTime.Now;
        var user = new User
        {
            UserName = input.UserName.Trim(),
            UserRoleId = input.UserRoleId!.Value,
            EmpNumber = input.EmpNumber,
            Status = input.Enabled,
            UserPassword = auth.HashPassword(input.Password),
            DateEntered = now,
            CreatedBy = currentUserId,
        };
        db.Users.Add(user);
        await db.SaveChangesAsync(ct);
        return user;
    }

    public async Task UpdateAsync(UserInput input, int? currentUserId, CancellationToken ct = default)
    {
        var user = await db.Users.FirstOrDefaultAsync(u => u.Id == input.Id && !u.Deleted, ct)
                   ?? throw new BusinessRuleException("User tidak ditemukan.");
        await ValidateCommonAsync(input, ct);

        if (input.Id == currentUserId && !input.Enabled)
            throw new BusinessRuleException("Anda tidak bisa menonaktifkan akun Anda sendiri.");
        if (user.UserRoleId != input.UserRoleId || !input.Enabled)
            await EnsureNotLastAdminAsync(user, ct);

        user.UserName = input.UserName.Trim();
        user.UserRoleId = input.UserRoleId!.Value;
        user.EmpNumber = input.EmpNumber;
        user.Status = input.Enabled;
        user.DateModified = DateTime.Now;
        user.ModifiedUserId = currentUserId;

        if (!string.IsNullOrEmpty(input.Password))
        {
            await ValidatePasswordAsync(input.Password, ct);
            user.UserPassword = auth.HashPassword(input.Password);
        }
        await db.SaveChangesAsync(ct);
    }

    public async Task DeleteAsync(int id, int? currentUserId, CancellationToken ct = default)
    {
        if (id == currentUserId) throw new BusinessRuleException("Anda tidak bisa menghapus akun Anda sendiri.");
        var user = await db.Users.FirstOrDefaultAsync(u => u.Id == id && !u.Deleted, ct)
                   ?? throw new BusinessRuleException("User tidak ditemukan.");
        await EnsureNotLastAdminAsync(user, ct);

        user.Deleted = true;
        user.DateModified = DateTime.Now;
        user.ModifiedUserId = currentUserId;
        await db.SaveChangesAsync(ct);
    }

    public async Task ChangePasswordAsync(int userId, string currentPassword, string newPassword, CancellationToken ct = default)
    {
        var user = await db.Users.FirstOrDefaultAsync(u => u.Id == userId && !u.Deleted, ct)
                   ?? throw new BusinessRuleException("User tidak ditemukan.");
        if (string.IsNullOrEmpty(user.UserPassword) || !AuthService.VerifyPassword(currentPassword, user.UserPassword))
            throw new BusinessRuleException("Password saat ini salah.");
        if (currentPassword == newPassword)
            throw new BusinessRuleException("Password baru harus berbeda dari password saat ini.");
        await ValidatePasswordAsync(newPassword, ct);

        user.UserPassword = auth.HashPassword(newPassword);
        user.DateModified = DateTime.Now;
        user.ModifiedUserId = userId;
        await db.SaveChangesAsync(ct);
    }

    private async Task ValidateCommonAsync(UserInput input, CancellationToken ct)
    {
        var name = input.UserName.Trim();
        if (name.Length < 5) throw new BusinessRuleException("Username minimal 5 karakter.");
        if (await db.Users.AnyAsync(u => u.UserName == name && !u.Deleted && u.Id != input.Id, ct))
            throw new BusinessRuleException($"Username '{name}' sudah dipakai.");
        if (input.UserRoleId is null || !await db.UserRoles.AnyAsync(r => r.Id == input.UserRoleId && r.IsAssignable == true, ct))
            throw new BusinessRuleException("User role tidak valid.");
        if (input.EmpNumber is null || !await db.Employees.AnyAsync(e => e.EmpNumber == input.EmpNumber && e.PurgedAt == null, ct))
            throw new BusinessRuleException("Employee tidak ditemukan.");
    }

    private async Task ValidatePasswordAsync(string password, CancellationToken ct)
    {
        var errors = (await PasswordPolicy.LoadAsync(db, ct)).Validate(password);
        if (errors.Count > 0) throw new BusinessRuleException("Password belum memenuhi aturan: " + string.Join(" ", errors));
    }

    /// <summary>Cegah sistem kehilangan Admin aktif terakhir.</summary>
    private async Task EnsureNotLastAdminAsync(User user, CancellationToken ct)
    {
        var adminRoleId = await db.UserRoles.Where(r => r.Name == Roles.Admin).Select(r => r.Id).FirstOrDefaultAsync(ct);
        if (user.UserRoleId != adminRoleId || !user.Status) return;
        var otherAdmins = await db.Users.CountAsync(u => u.Id != user.Id && !u.Deleted && u.Status && u.UserRoleId == adminRoleId, ct);
        if (otherAdmins == 0) throw new BusinessRuleException("Tidak bisa: ini satu-satunya Admin aktif.");
    }
}
