using Microsoft.Extensions.Caching.Memory;
using OrangeHRM.Core.Security;
using OrangeHRM.Core.Services;
using OrangeHRM.Entities;

namespace OrangeHRM.Tests;

public class AuthServiceTests
{
    /// <summary>Hash format PHP password_hash(): prefix $2y$ (algoritma sama dengan $2a$/$2b$).</summary>
    private static string PhpStyleHash(string password)
    {
        var hash = BCrypt.Net.BCrypt.HashPassword(password, 4);
        return "$2y$" + hash[4..];
    }

    [Fact]
    public void VerifyPassword_AcceptsPhp2yHash()
    {
        var hash = PhpStyleHash("Secret#123");
        Assert.StartsWith("$2y$", hash);
        Assert.True(AuthService.VerifyPassword("Secret#123", hash));
        Assert.False(AuthService.VerifyPassword("wrong", hash));
        Assert.False(AuthService.VerifyPassword("x", "not-a-bcrypt-hash"));
    }

    [Fact]
    public async Task Validate_ReturnsUser_OnlyWhenActive()
    {
        await using var db = TestDb.Create();
        db.Users.Add(new User { Id = 1, UserName = "Admin", UserPassword = PhpStyleHash("pw"), UserRoleId = 1, EmpNumber = 1, Status = true });
        db.Users.Add(new User { Id = 2, UserName = "Disabled", UserPassword = PhpStyleHash("pw"), UserRoleId = 1, Status = false });
        db.Users.Add(new User { Id = 3, UserName = "Deleted", UserPassword = PhpStyleHash("pw"), UserRoleId = 1, Deleted = true });
        await db.SaveChangesAsync();
        var svc = new AuthService(db, new PermissionService(db, new MemoryCache(new MemoryCacheOptions())));

        var ok = await svc.ValidateAsync("Admin", "pw");
        Assert.NotNull(ok);
        Assert.True(ok!.IsAdmin);
        Assert.Equal(1, ok.EmpNumber);
        Assert.Equal("OrangeHRM Admin", ok.DisplayName);
        Assert.Contains(Roles.Ess, ok.Roles); // user yang terhubung ke employee juga mendapat role ESS

        Assert.Null(await svc.ValidateAsync("Admin", "salah"));
        Assert.Null(await svc.ValidateAsync("Disabled", "pw"));
        Assert.Null(await svc.ValidateAsync("Deleted", "pw"));
        Assert.Null(await svc.ValidateAsync("TidakAda", "pw"));
    }
}
