using System.Globalization;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using OrangeHRM.Data;
using OrangeHRM.Entities;

namespace OrangeHRM.Core.Services;

/// <summary>Akses key-value hs_hr_config dengan cache.</summary>
public interface IConfigService
{
    Task<string?> GetAsync(string name, CancellationToken ct = default);
    Task SetAsync(string name, string value, CancellationToken ct = default);

    /// <summary>Format tanggal aplikasi dalam format .NET (dari admin.localization.default_date_format).</summary>
    Task<string> GetDateFormatAsync(CancellationToken ct = default);
}

public class ConfigService(OrangeHRMContext db, IMemoryCache cache) : IConfigService
{
    public const string DateFormatKey = "admin.localization.default_date_format";
    public const string DefaultLanguageKey = "admin.localization.default_language";
    public const string UseBrowserLanguageKey = "admin.localization.use_browser_language";

    private static string CacheKey(string name) => "cfg:" + name;

    public async Task<string?> GetAsync(string name, CancellationToken ct = default)
    {
        if (cache.TryGetValue(CacheKey(name), out string? cached)) return cached;
        var value = await db.Config.AsNoTracking().Where(c => c.Name == name).Select(c => c.Value).FirstOrDefaultAsync(ct);
        cache.Set(CacheKey(name), value, TimeSpan.FromMinutes(10));
        return value;
    }

    public async Task SetAsync(string name, string value, CancellationToken ct = default)
    {
        var row = await db.Config.FirstOrDefaultAsync(c => c.Name == name, ct);
        if (row is null) db.Config.Add(new ConfigEntry { Name = name, Value = value });
        else row.Value = value;
        await db.SaveChangesAsync(ct);
        cache.Remove(CacheKey(name));
    }

    public async Task<string> GetDateFormatAsync(CancellationToken ct = default) =>
        DateFormats.PhpToDotNet(await GetAsync(DateFormatKey, ct) ?? "Y-m-d");
}

/// <summary>Konversi format tanggal PHP (dipakai OrangeHRM) ke format .NET.</summary>
public static class DateFormats
{
    /// <summary>Pilihan format tanggal seperti di OrangeHRM Admin → Localization.</summary>
    public static readonly IReadOnlyList<string> PhpOptions = new[]
    {
        "Y-m-d", "Y-d-m", "d-m-Y", "m-d-Y", "Y/m/d", "Y m d", "d/m/Y", "m/d/Y", "d.m.Y", "d M Y", "D, d M Y", "Y-M-d",
    };

    public static string PhpToDotNet(string php)
    {
        var sb = new StringBuilder();
        foreach (var ch in php)
        {
            sb.Append(ch switch
            {
                'Y' => "yyyy",
                'y' => "yy",
                'm' => "MM",
                'n' => "M",
                'd' => "dd",
                'j' => "d",
                'M' => "MMM",
                'F' => "MMMM",
                'D' => "ddd",
                'l' => "dddd",
                _ when char.IsLetter(ch) => $"'{ch}'",
                '\\' or '\'' or '"' or '%' => "\\" + ch,
                _ => ch.ToString(),
            });
        }
        return sb.ToString();
    }

    /// <summary>Contoh tampilan format untuk dropdown.</summary>
    public static string Sample(string php) =>
        new DateTime(2026, 12, 31).ToString(PhpToDotNet(php), CultureInfo.InvariantCulture);
}
