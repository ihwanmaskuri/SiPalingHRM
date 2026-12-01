using Microsoft.EntityFrameworkCore;
using OrangeHRM.Data;

namespace OrangeHRM.Core.Security;

/// <summary>Aturan kekuatan password dari hs_hr_config (auth.password_policy.*), sama seperti OrangeHRM.</summary>
public record PasswordPolicy(
    bool Enforce,
    int MinLength,
    int MinLowercase,
    int MinUppercase,
    int MinNumbers,
    int MinSpecial,
    bool SpacesAllowed)
{
    public const int MaxLength = 64;
    public static readonly PasswordPolicy Default = new(true, 8, 1, 1, 1, 1, false);

    public static async Task<PasswordPolicy> LoadAsync(OrangeHRMContext db, CancellationToken ct = default)
    {
        var cfg = await db.Config.AsNoTracking()
            .Where(c => c.Name.StartsWith("auth.password_policy."))
            .ToDictionaryAsync(c => c.Name, c => c.Value, ct);

        int I(string key, int def) => cfg.TryGetValue("auth.password_policy." + key, out var v) && int.TryParse(v, out var n) ? n : def;
        bool B(string key, bool def) => cfg.TryGetValue("auth.password_policy." + key, out var v)
            ? v.Equals("on", StringComparison.OrdinalIgnoreCase) || v.Equals("true", StringComparison.OrdinalIgnoreCase) || v == "1"
            : def;

        return new PasswordPolicy(
            B("enforce_password_strength", Default.Enforce),
            I("min_password_length", Default.MinLength),
            I("min_lowercase_letters", Default.MinLowercase),
            I("min_uppercase_letters", Default.MinUppercase),
            I("min_numbers_in_password", Default.MinNumbers),
            I("min_special_characters", Default.MinSpecial),
            B("is_spaces_allowed", Default.SpacesAllowed));
    }

    /// <summary>Daftar pelanggaran; kosong = password valid.</summary>
    public IReadOnlyList<string> Validate(string? password)
    {
        var errors = new List<string>();
        var pw = password ?? string.Empty;
        if (pw.Length > MaxLength) errors.Add($"Password maksimal {MaxLength} karakter.");
        if (pw.Length < MinLength) errors.Add($"Password minimal {MinLength} karakter.");
        if (!Enforce) return errors;

        if (pw.Count(char.IsLower) < MinLowercase) errors.Add($"Minimal {MinLowercase} huruf kecil.");
        if (pw.Count(char.IsUpper) < MinUppercase) errors.Add($"Minimal {MinUppercase} huruf besar.");
        if (pw.Count(char.IsDigit) < MinNumbers) errors.Add($"Minimal {MinNumbers} angka.");
        if (pw.Count(c => !char.IsLetterOrDigit(c) && !char.IsWhiteSpace(c)) < MinSpecial)
            errors.Add($"Minimal {MinSpecial} karakter khusus (mis. !@#$%).");
        if (!SpacesAllowed && pw.Any(char.IsWhiteSpace)) errors.Add("Password tidak boleh mengandung spasi.");
        return errors;
    }
}
