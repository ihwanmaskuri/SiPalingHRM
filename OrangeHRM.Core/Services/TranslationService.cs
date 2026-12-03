using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using OrangeHRM.Data;

namespace OrangeHRM.Core.Services;

public record LanguageOption(string Code, string Name);

/// <summary>
/// Terjemahan UI dari tabel OrangeHRM ohrm_i18n_lang_string + ohrm_i18n_translate.
/// Kunci = teks sumber bahasa Inggris (kolom value) atau "group.unit_id"; bila tidak ada terjemahan, teks sumber dipakai.
/// </summary>
public interface ITranslationService
{
    Task<IReadOnlyDictionary<string, string>> GetTranslationsAsync(string languageCode, CancellationToken ct = default);
    /// <summary>Bahasa yang bisa dipilih: sudah ditambahkan (added) atau punya terjemahan.</summary>
    Task<List<LanguageOption>> GetLanguagesAsync(CancellationToken ct = default);
    /// <summary>Urutan: pilihan user (cookie) → bahasa browser (bila diaktifkan) → default Localization.</summary>
    Task<string> ResolveAsync(string? userChoice, string? acceptLanguage, CancellationToken ct = default);
    void Invalidate();
}

public class TranslationService(OrangeHRMContext db, IConfigService config, IMemoryCache cache) : ITranslationService
{
    public const string DefaultLanguage = "en_US";
    private static readonly TimeSpan Duration = TimeSpan.FromMinutes(30);
    private static CancellationTokenSource _version = new();

    public async Task<IReadOnlyDictionary<string, string>> GetTranslationsAsync(string languageCode, CancellationToken ct = default)
    {
        if (string.Equals(languageCode, DefaultLanguage, StringComparison.OrdinalIgnoreCase)) return Empty;
        return await cache.GetOrCreateAsync("i18n:" + languageCode, async e =>
        {
            e.AbsoluteExpirationRelativeToNow = Duration;
            e.AddExpirationToken(new Microsoft.Extensions.Primitives.CancellationChangeToken(_version.Token));
            var rows = await (from s in db.I18nLangStrings.AsNoTracking()
                              join t in db.I18nTranslates.AsNoTracking() on s.Id equals t.LangStringId
                              join l in db.I18nLanguages.AsNoTracking() on t.LanguageId equals l.Id
                              join g in db.I18nGroups.AsNoTracking() on s.GroupId equals g.Id into gs
                              from g in gs.DefaultIfEmpty()
                              where l.Code == languageCode && t.Value != null && t.Value != ""
                              orderby s.Id
                              select new { s.Value, s.UnitId, Group = g == null ? null : g.Name, Translated = t.Value }).ToListAsync(ct);
            var dict = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (var r in rows)
            {
                if (r.Group is not null && r.UnitId is not null) dict[$"{r.Group}.{r.UnitId}"] = r.Translated!;
                // teks Inggris yang sama di beberapa group: pakai terjemahan pertama (group general didahulukan oleh urutan id)
                if (r.Value is not null) dict.TryAdd(r.Value, r.Translated!);
            }
            return (IReadOnlyDictionary<string, string>)dict;
        }) ?? Empty;
    }

    private static readonly IReadOnlyDictionary<string, string> Empty = new Dictionary<string, string>();

    public async Task<List<LanguageOption>> GetLanguagesAsync(CancellationToken ct = default) =>
        (await cache.GetOrCreateAsync("i18n:languages", async e =>
        {
            e.AbsoluteExpirationRelativeToNow = Duration;
            e.AddExpirationToken(new Microsoft.Extensions.Primitives.CancellationChangeToken(_version.Token));
            return await db.I18nLanguages.AsNoTracking()
                .Where(l => l.Enabled == 1 && (l.Added == 1 || db.I18nTranslates.Any(t => t.LanguageId == l.Id)))
                .OrderBy(l => l.Name).Select(l => new LanguageOption(l.Code, l.Name ?? l.Code)).ToListAsync(ct);
        }))!;

    public async Task<string> ResolveAsync(string? userChoice, string? acceptLanguage, CancellationToken ct = default)
    {
        var languages = await GetLanguagesAsync(ct);
        string? Match(string? code)
        {
            if (string.IsNullOrWhiteSpace(code)) return null;
            var c = code.Trim().Replace('-', '_');
            return languages.FirstOrDefault(l => string.Equals(l.Code, c, StringComparison.OrdinalIgnoreCase))?.Code
                   ?? languages.FirstOrDefault(l => l.Code.Split('_')[0].Equals(c.Split('_')[0], StringComparison.OrdinalIgnoreCase))?.Code;
        }

        if (Match(userChoice) is { } chosen) return chosen;
        if (string.Equals(await config.GetAsync(ConfigService.UseBrowserLanguageKey, ct), "Yes", StringComparison.OrdinalIgnoreCase) && acceptLanguage is not null)
            foreach (var part in acceptLanguage.Split(','))
                if (Match(part.Split(';')[0]) is { } browser) return browser;
        return Match(await config.GetAsync(ConfigService.DefaultLanguageKey, ct)) ?? DefaultLanguage;
    }

    public void Invalidate() => ResetCache();

    /// <summary>Kosongkan cache terjemahan &amp; daftar bahasa (mis. setelah Localization diubah).</summary>
    public static void ResetCache()
    {
        // tidak di-Dispose: thread lain mungkin masih membaca Token lama
        var old = Interlocked.Exchange(ref _version, new CancellationTokenSource());
        old.Cancel();
    }
}
