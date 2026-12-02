using System.Globalization;

namespace OrangeHRM.Core.Services;

/// <summary>
/// Format tampilan sesuai Admin → Localization (format tanggal dari hs_hr_config).
/// Dipakai di view: <c>@Fmt.Date(model.JoinedDate)</c>.
/// </summary>
public class AppFormat(IConfigService config)
{
    private string? _dateFormat;

    /// <summary>Format tanggal .NET; dibaca sekali per request (nilai config sendiri di-cache 10 menit).</summary>
    public string DateFormat => _dateFormat ??= config.GetDateFormatAsync().GetAwaiter().GetResult();

    public string Date(DateTime? value, string empty = "-") =>
        value.HasValue ? value.Value.ToString(DateFormat, CultureInfo.InvariantCulture) : empty;

    public string DateAndTime(DateTime? value, string empty = "-") =>
        value.HasValue ? value.Value.ToString(DateFormat + " HH:mm", CultureInfo.InvariantCulture) : empty;
}
