using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using OrangeHRM.Core.Auditing;
using OrangeHRM.Core.Security;
using OrangeHRM.Entities;

namespace OrangeHRM.Tests;

public class AuditTests
{
    private static AuditInterceptor Interceptor(bool enabled = true)
    {
        var http = new HttpContextAccessor { HttpContext = new DefaultHttpContext() };
        http.HttpContext.User = new ClaimsPrincipal(new ClaimsIdentity(new[]
        {
            new Claim(ClaimTypes.NameIdentifier, "1"), new Claim(ClaimTypes.Name, "Admin"), new Claim(UserAccess.EmpNumberClaim, "1"),
        }, "test"));
        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?> { ["Audit:Enabled"] = enabled.ToString() }).Build();
        return new AuditInterceptor(http, new AuditState(), config, NullLogger<AuditInterceptor>.Instance);
    }

    [Fact]
    public async Task Records_Insert_Update_Delete_WithUser_AndMasksSecrets()
    {
        await using var db = TestDb.Create(Interceptor());
        db.AuditLogs.RemoveRange(db.AuditLogs);   // abaikan seed TestDb (disimpan sinkron sebelum interceptor dipakai)
        await db.SaveChangesAsync();

        var c = new Customer { Name = "ACME" };
        db.Customers.Add(c);
        await db.SaveChangesAsync();
        c.Name = "ACME Corp";
        await db.SaveChangesAsync();
        db.Customers.Remove(c);
        await db.SaveChangesAsync();

        db.Users.Add(new User { Id = 50, UserRoleId = 1, UserName = "budi", UserPassword = "$2y$12$rahasia" });
        await db.SaveChangesAsync();

        var logs = db.AuditLogs.OrderBy(a => a.Id).ToList();
        Assert.Equal(new[] { "INSERT", "UPDATE", "DELETE", "INSERT" }, logs.Select(l => l.Action).ToArray());
        Assert.All(logs, l => Assert.Equal("Admin", l.UserName));
        Assert.Equal(c.Id.ToString(), logs[0].EntityKey);                 // key identity terisi setelah insert
        Assert.Contains("\"old\":\"ACME\"", logs[1].Changes);
        Assert.Contains("\"new\":\"ACME Corp\"", logs[1].Changes);
        Assert.Equal("ohrm_customer", logs[2].TableName);
        Assert.DoesNotContain("rahasia", logs[3].Changes);
        Assert.Contains("***", logs[3].Changes);
    }

    [Fact]
    public async Task Disabled_ByConfig_WritesNothing()
    {
        await using var db = TestDb.Create(Interceptor(enabled: false));
        db.Customers.Add(new Customer { Name = "X" });
        await db.SaveChangesAsync();
        Assert.Empty(db.AuditLogs);
    }
}
