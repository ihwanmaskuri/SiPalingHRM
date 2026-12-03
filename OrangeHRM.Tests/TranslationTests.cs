using Microsoft.Extensions.Caching.Memory;
using OrangeHRM.Core.Services;
using OrangeHRM.Entities;

namespace OrangeHRM.Tests;

public class TranslationTests
{
    private static (TranslationService Svc, ConfigService Config) Setup(OrangeHRM.Data.OrangeHRMContext db)
    {
        TranslationService.ResetCache();
        db.I18nLanguages.AddRange(
            new I18nLanguage { Id = 4, Name = "English (United States)", Code = "en_US", Enabled = 1, Added = 1 },
            new I18nLanguage { Id = 285, Name = "Indonesian (Indonesia)", Code = "id_ID", Enabled = 1, Added = 0 },
            new I18nLanguage { Id = 287, Name = "Italian (Italy)", Code = "it_IT", Enabled = 1, Added = 0 });   // tanpa terjemahan
        db.I18nGroups.AddRange(new I18nGroup { Id = 1, Name = "general" }, new I18nGroup { Id = 2, Name = "leave" });
        db.I18nLangStrings.AddRange(
            new I18nLangString { Id = 1, GroupId = 1, UnitId = "search", Value = "Search" },
            new I18nLangString { Id = 2, GroupId = 2, UnitId = "leave", Value = "Leave" },
            new I18nLangString { Id = 3, GroupId = 1, UnitId = "save", Value = "Save" });
        db.I18nTranslates.AddRange(
            new I18nTranslate { Id = 1, LangStringId = 1, LanguageId = 285, Value = "Cari" },
            new I18nTranslate { Id = 2, LangStringId = 2, LanguageId = 285, Value = "Cuti" },
            new I18nTranslate { Id = 3, LangStringId = 3, LanguageId = 285, Value = "" });          // kosong = belum diterjemahkan
        db.SaveChanges();
        var cache = new MemoryCache(new MemoryCacheOptions());
        var config = new ConfigService(db, cache);
        return (new TranslationService(db, config, cache), config);
    }

    [Fact]
    public async Task Translations_ByValueAndKey_FallbackWhenEmpty()
    {
        await using var db = TestDb.Create();
        var (svc, _) = Setup(db);
        var id = await svc.GetTranslationsAsync("id_ID");
        Assert.Equal("Cari", id["Search"]);
        Assert.Equal("Cuti", id["leave.leave"]);
        Assert.False(id.ContainsKey("Save"));
        Assert.Empty(await svc.GetTranslationsAsync("en_US"));
    }

    [Fact]
    public async Task Resolve_CookieThenBrowserThenDefault()
    {
        await using var db = TestDb.Create();
        var (svc, config) = Setup(db);
        Assert.Equal(new[] { "en_US", "id_ID" }, (await svc.GetLanguagesAsync()).Select(l => l.Code).OrderBy(c => c).ToArray());

        await config.SetAsync(ConfigService.DefaultLanguageKey, "en_US");
        Assert.Equal("id_ID", await svc.ResolveAsync("id_ID", null));
        Assert.Equal("en_US", await svc.ResolveAsync("xx_YY", "id-ID,id;q=0.9"));       // browser belum diaktifkan
        await config.SetAsync(ConfigService.UseBrowserLanguageKey, "Yes");
        Assert.Equal("id_ID", await svc.ResolveAsync(null, "id,en;q=0.8"));             // cocok per kode bahasa
        Assert.Equal("en_US", await svc.ResolveAsync("it_IT", "fr-FR"));                // it_IT tanpa terjemahan tidak tersedia
    }
}
