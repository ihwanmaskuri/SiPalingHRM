using OrangeHRM.Core;
using OrangeHRM.Core.Services;
using OrangeHRM.Entities;

namespace OrangeHRM.Tests;

public class DirectoryTests
{
    [Fact]
    public async Task Search_ActiveOnly_WithLocationAndPaging()
    {
        await using var db = TestDb.Create();
        db.Locations.Add(new Location { Id = 1, Name = "Jakarta", CountryCode = "ID" });
        db.EmpLocations.Add(new EmpLocation { EmpNumber = 2, LocationId = 1 });
        db.Employees.Add(new Employee { EmpNumber = 3, FirstName = "Lama", LastName = "Keluar", TerminationId = 1 });
        await db.SaveChangesAsync();
        var svc = new DirectoryService(db);

        var (all, total) = await svc.SearchAsync(null, null, null, 1, 10);
        Assert.Equal(2, total);
        Assert.DoesNotContain(all, e => e.EmpNumber == 3);
        var (byLoc, _) = await svc.SearchAsync(null, null, 1, 1, 10);
        Assert.Equal("Jakarta", Assert.Single(byLoc).Location);
        Assert.Single((await svc.SearchAsync("Budi", null, null, 1, 10)).Items);
        Assert.Single((await svc.SearchAsync(null, null, null, 2, 1)).Items);
        Assert.False(await svc.IsListedAsync(3));
    }
}

public class BuzzTests
{
    private static readonly UploadedFile Jpg = new("a.jpg", "image/jpeg", new byte[] { 1, 2, 3 });

    [Fact]
    public async Task Post_Share_Like_Comment_Delete()
    {
        await using var db = TestDb.Create();
        var svc = new BuzzService(db);

        await Assert.ThrowsAsync<BusinessRuleException>(() => svc.CreatePostAsync(2, "  ", Array.Empty<UploadedFile>()));
        await Assert.ThrowsAsync<BusinessRuleException>(() => svc.CreatePostAsync(2, "x", new[] { new UploadedFile("a.svg", "image/svg+xml", new byte[] { 1 }) }));
        var post = await svc.CreatePostAsync(2, "Halo semua", new[] { Jpg });
        var share = await svc.ShareAsync(post.Id, 1, "Mantap");

        Assert.True(await svc.ToggleLikeAsync(post.Id, 1));
        Assert.True(await svc.ToggleLikeAsync(post.Id, 2));
        Assert.False(await svc.ToggleLikeAsync(post.Id, 2));       // unlike
        var c = await svc.AddCommentAsync(post.Id, 1, "Halo juga");
        Assert.True(await svc.ToggleCommentLikeAsync(c.Id, 2));

        var (feed, total) = await svc.FeedAsync(2, "recent", 1, 10);
        Assert.Equal(2, total);
        var original = feed.Single(i => i.ShareId == post.Id);
        Assert.Equal(1, original.Likes);
        Assert.Equal(1, original.Comments);
        Assert.Single(original.PhotoIds);
        var shared = feed.Single(i => i.ShareId == share.Id);
        Assert.True(shared.IsShare);
        Assert.Equal("Halo semua", shared.PostText);
        Assert.Equal("Budi Santoso", shared.PostAuthorName);
        Assert.Equal(post.Id, (await svc.FeedAsync(2, "likes", 1, 10)).Items[0].ShareId);

        await Assert.ThrowsAsync<BusinessRuleException>(() => svc.UpdateAsync(post.Id, 1, "hack"));           // bukan pemilik
        await svc.UpdateAsync(post.Id, 2, "Halo semua (edit)");
        Assert.True((await svc.GetAsync(post.Id, 2))!.Edited);
        Assert.True(Assert.Single(await svc.GetCommentsAsync(post.Id, 2)).LikedByMe);

        await Assert.ThrowsAsync<BusinessRuleException>(() => svc.DeleteAsync(post.Id, 1, isAdmin: false));
        await svc.DeleteAsync(post.Id, 1, isAdmin: true);                                                       // admin boleh; share & komentar ikut terhapus
        Assert.Empty(db.BuzzShares);
        Assert.Empty(db.BuzzComments);
        Assert.Empty(db.BuzzLikesOnComment);
        Assert.Empty(db.BuzzPhotos);
        Assert.Empty(db.BuzzPosts);
    }
}

public class MaintenanceTests
{
    [Fact]
    public async Task PurgeEmployee_AnonymizesAndDeactivatesUser()
    {
        await using var db = TestDb.Create();
        var e = db.Employees.Find(2)!;
        e.Mobile = "0812"; e.WorkEmail = "budi@x.id"; e.Birthday = new DateTime(1990, 1, 1); e.Custom1 = "rahasia";
        db.EmergencyContacts.Add(new EmergencyContact { EmpNumber = 2, SeqNo = 1, Name = "Ibu" });
        db.Users.Add(new User { Id = 10, UserRoleId = 1, EmpNumber = 2, UserName = "budi", UserPassword = "x" });
        await db.SaveChangesAsync();
        var svc = new MaintenanceService(db, new RecruitmentService(db));

        await Assert.ThrowsAsync<BusinessRuleException>(() => svc.PurgeEmployeeAsync(2));     // masih aktif
        Assert.Empty(await svc.GetPurgeableEmployeesAsync(null));

        db.EmpTerminations.Add(new EmpTermination { Id = 5, EmpNumber = 2, TerminationDate = new DateTime(2026, 6, 30) });
        e.TerminationId = 5;
        await db.SaveChangesAsync();
        Assert.Single(await svc.GetPurgeableEmployeesAsync("Budi"));

        var export = await svc.ExportEmployeeDataAsync(2);
        Assert.Single((System.Collections.IEnumerable)export["emergencyContacts"]!);

        await svc.PurgeEmployeeAsync(2);
        var p = db.Employees.Find(2)!;
        Assert.Equal(MaintenanceService.PurgedName, p.FirstName);
        Assert.Null(p.Mobile);
        Assert.Null(p.Birthday);
        Assert.Null(p.Custom1);
        Assert.NotNull(p.PurgedAt);
        Assert.Empty(db.EmergencyContacts);
        Assert.True(db.Users.Find(10)!.Deleted);
        await Assert.ThrowsAsync<BusinessRuleException>(() => svc.PurgeEmployeeAsync(2));     // sudah di-purge
    }
}
