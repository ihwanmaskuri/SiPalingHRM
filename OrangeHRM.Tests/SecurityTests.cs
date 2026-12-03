using Microsoft.Extensions.Caching.Memory;
using OrangeHRM.Core;
using OrangeHRM.Core.Security;
using OrangeHRM.Core.Services;
using OrangeHRM.Entities;

namespace OrangeHRM.Tests;

public class PermissionServiceTests
{
    private static PermissionService Create(OrangeHRM.Data.OrangeHRMContext db) =>
        new(db, new MemoryCache(new MemoryCacheOptions()));

    private static void SeedPermissions(OrangeHRM.Data.OrangeHRMContext db)
    {
        db.UserRoles.Add(new UserRole { Id = 2, Name = Roles.Ess, DisplayName = "ESS" });
        db.UserRoles.Add(new UserRole { Id = 3, Name = Roles.Supervisor, DisplayName = "Supervisor" });
        db.Modules.Add(new Module { Id = 1, Name = "leave" });
        db.Screens.Add(new Screen { Id = 16, Name = "Leave List", ModuleId = 1, ActionUrl = "viewLeaveList" });
        db.Screens.Add(new Screen { Id = 48, Name = "My Leave", ModuleId = 1, ActionUrl = "viewMyLeaveList" });
        db.UserRoleScreens.Add(new UserRoleScreen { Id = 1, UserRoleId = 3, ScreenId = 16, CanRead = true });
        db.UserRoleScreens.Add(new UserRoleScreen { Id = 2, UserRoleId = 2, ScreenId = 48, CanRead = true });
        db.DataGroups.Add(new DataGroup { Id = 1, Name = "leave_list" });
        db.UserRoleDataGroups.Add(new UserRoleDataGroup { Id = 1, UserRoleId = 2, DataGroupId = 1, CanRead = 1, Self = 1 });
        db.UserRoleDataGroups.Add(new UserRoleDataGroup { Id = 2, UserRoleId = 3, DataGroupId = 1, CanRead = 1, CanUpdate = 1, Self = 0 });
        db.SaveChanges();
    }

    [Fact]
    public async Task EffectiveRoles_AddsEssAndSupervisor()
    {
        await using var db = TestDb.Create();
        db.EmpReportTos.Add(new EmpReportTo { SupervisorEmpNumber = 1, SubordinateEmpNumber = 2, ReportingMode = 1 });
        await db.SaveChangesAsync();
        var svc = Create(db);

        var roles = await svc.GetEffectiveRolesAsync(Roles.Admin, 1);
        Assert.Equal(new[] { Roles.Admin, Roles.Ess, Roles.Supervisor }, roles);

        Assert.Equal(new[] { Roles.Ess }, await svc.GetEffectiveRolesAsync(Roles.Ess, 2));
        Assert.Equal(new[] { Roles.Admin }, await svc.GetEffectiveRolesAsync(Roles.Admin, null));
    }

    [Fact]
    public async Task ScreenPermission_IsUnionOfRoles()
    {
        await using var db = TestDb.Create();
        SeedPermissions(db);
        var svc = Create(db);

        Assert.True(await svc.CanAccessScreenAsync(new[] { Roles.Ess }, "viewMyLeaveList"));
        Assert.False(await svc.CanAccessScreenAsync(new[] { Roles.Ess }, "viewLeaveList"));
        Assert.True(await svc.CanAccessScreenAsync(new[] { Roles.Ess, Roles.Supervisor }, "viewLeaveList"));
        Assert.False(await svc.CanAccessScreenAsync(new[] { Roles.Supervisor }, "viewLeaveList", ScreenAccess.Delete));
    }

    [Fact]
    public async Task DataGroup_SelfRowsApplyOnlyToOwnData()
    {
        await using var db = TestDb.Create();
        SeedPermissions(db);
        var svc = Create(db);

        Assert.True((await svc.GetDataGroupPermissionAsync(new[] { Roles.Ess }, "leave_list", self: true)).Read);
        Assert.False((await svc.GetDataGroupPermissionAsync(new[] { Roles.Ess }, "leave_list", self: false)).Read);
        var sup = await svc.GetDataGroupPermissionAsync(new[] { Roles.Supervisor }, "leave_list", self: false);
        Assert.True(sup.Read && sup.Update && !sup.Delete);
    }

    [Fact]
    public async Task Subordinates_AreRecursive_AndCycleSafe()
    {
        await using var db = TestDb.Create();
        db.EmpReportTos.AddRange(
            new EmpReportTo { SupervisorEmpNumber = 1, SubordinateEmpNumber = 2, ReportingMode = 1 },
            new EmpReportTo { SupervisorEmpNumber = 2, SubordinateEmpNumber = 3, ReportingMode = 1 },
            new EmpReportTo { SupervisorEmpNumber = 3, SubordinateEmpNumber = 1, ReportingMode = 2 }); // siklus
        await db.SaveChangesAsync();
        var svc = Create(db);

        Assert.Equal(new[] { 2, 3 }, (await svc.GetSubordinatesAsync(1)).OrderBy(x => x));
        Assert.True(await svc.IsSupervisorOfAsync(1, 3));
        Assert.False(await svc.IsSupervisorOfAsync(3, 4));
    }
}

public class PasswordPolicyTests
{
    [Theory]
    [InlineData("Admin@rsaCZw1D", true)]
    [InlineData("short1!", false)]          // terlalu pendek, tanpa huruf besar
    [InlineData("alllowercase1!", false)]   // tanpa huruf besar
    [InlineData("NoSpecial123", false)]     // tanpa karakter khusus
    [InlineData("With Space1!", false)]     // spasi tidak boleh
    public void Default_Policy(string password, bool valid) =>
        Assert.Equal(valid, PasswordPolicy.Default.Validate(password).Count == 0);
}

public class UserServiceTests
{
    private static (UserService svc, OrangeHRM.Data.OrangeHRMContext db) Create()
    {
        var db = TestDb.Create();
        db.UserRoles.Add(new UserRole { Id = 2, Name = Roles.Ess, DisplayName = "ESS", IsAssignable = true });
        db.UserRoles.Find(1)!.IsAssignable = true;
        db.Users.Add(new User { Id = 1, UserName = "Admin", UserRoleId = 1, EmpNumber = 1, Status = true,
            UserPassword = BCrypt.Net.BCrypt.HashPassword("Admin@123x", 4) });
        db.SaveChanges();
        var perms = new PermissionService(db, new MemoryCache(new MemoryCacheOptions()));
        return (new UserService(db, new AuthService(db, perms)), db);
    }

    [Fact]
    public async Task Create_ValidatesUsernamePasswordAndHashes()
    {
        var (svc, db) = Create();
        await using var _ = db;

        await Assert.ThrowsAsync<BusinessRuleException>(() => svc.CreateAsync(
            new UserInput { UserName = "budi.s", UserRoleId = 2, EmpNumber = 2, Password = "lemah" }, 1));
        await Assert.ThrowsAsync<BusinessRuleException>(() => svc.CreateAsync(
            new UserInput { UserName = "Admin", UserRoleId = 2, EmpNumber = 2, Password = "Kuat#Sekali1" }, 1));

        var u = await svc.CreateAsync(new UserInput { UserName = "budi.s", UserRoleId = 2, EmpNumber = 2, Password = "Kuat#Sekali1" }, 1);
        Assert.True(AuthService.VerifyPassword("Kuat#Sekali1", u.UserPassword!));
        Assert.Equal(1, u.CreatedBy);
    }

    [Fact]
    public async Task Delete_SelfOrLastAdmin_Throws()
    {
        var (svc, db) = Create();
        await using var _ = db;
        await Assert.ThrowsAsync<BusinessRuleException>(() => svc.DeleteAsync(1, currentUserId: 1));

        var other = await svc.CreateAsync(new UserInput { UserName = "budi.s", UserRoleId = 2, EmpNumber = 2, Password = "Kuat#Sekali1" }, 1);
        await Assert.ThrowsAsync<BusinessRuleException>(() => svc.DeleteAsync(1, currentUserId: other.Id)); // Admin terakhir
        await svc.DeleteAsync(other.Id, currentUserId: 1);
        Assert.True(db.Users.Single(x => x.Id == other.Id).Deleted);
    }

    [Fact]
    public async Task ChangePassword_RequiresCurrentPassword()
    {
        var (svc, db) = Create();
        await using var _ = db;
        await Assert.ThrowsAsync<BusinessRuleException>(() => svc.ChangePasswordAsync(1, "salah", "Baru#Kuat123"));
        await svc.ChangePasswordAsync(1, "Admin@123x", "Baru#Kuat123");
        Assert.True(AuthService.VerifyPassword("Baru#Kuat123", db.Users.Single(x => x.Id == 1).UserPassword!));
    }
}
