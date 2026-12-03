using System.Globalization;
using System.Text;
using Microsoft.EntityFrameworkCore;
using OrangeHRM.Data;
using OrangeHRM.Entities;

namespace OrangeHRM.Core.Services;

public record ImportRowError(int Row, string Message);
public record ImportResult(int Imported, int Failed, IReadOnlyList<ImportRowError> Errors);

/// <summary>
/// PIM → Configuration → Data Import. Format CSV sama dengan template OrangeHRM
/// (importData.csv): kolom wajib first_name, last_name; tanggal yyyy-mm-dd; gender Male/Female.
/// Baris yang gagal dilewati, baris lain tetap diimpor.
/// </summary>
public interface IEmployeeImportService
{
    string Template { get; }
    Task<ImportResult> ImportAsync(Stream csv, CancellationToken ct = default);
}

public class EmployeeImportService(OrangeHRMContext db, IEmployeeService employees) : IEmployeeImportService
{
    public const int MaxRows = 1000;

    public static readonly string[] Columns =
    {
        "first_name", "middle_name", "last_name", "employee_id", "other_id", "driver's_license_no", "license_expiry_date",
        "gender", "marital_status", "nationality", "date_of_birth", "address_street_1", "address_street_2", "city",
        "state/province", "zip/postal_code", "country", "home_telephone", "mobile", "work_telephone", "work_email", "other_email",
    };

    public string Template => string.Join(",", Columns) + "\r\n" +
        "Budi,,Santoso,0101,,,,Male,Married,Indonesian,1990-05-17,Jl. Sudirman 1,,Jakarta,DKI Jakarta,10220,Indonesia,,08123456789,,budi@contoh.co.id,\r\n";

    public async Task<ImportResult> ImportAsync(Stream csv, CancellationToken ct = default)
    {
        using var reader = new StreamReader(csv, Encoding.UTF8, detectEncodingFromByteOrderMarks: true);
        var rows = Parse(await reader.ReadToEndAsync(ct));
        if (rows.Count == 0) throw new BusinessRuleException("File CSV kosong.");

        var header = rows[0].Select(h => h.Trim().ToLowerInvariant()).ToList();
        int Col(string name) => header.IndexOf(name);
        if (Col("first_name") < 0 || Col("last_name") < 0)
            throw new BusinessRuleException("Header CSV tidak sesuai template (kolom first_name dan last_name wajib ada).");
        if (rows.Count - 1 > MaxRows) throw new BusinessRuleException($"Maksimal {MaxRows} baris per import.");

        var nationalities = await db.Nationalities.AsNoTracking().ToListAsync(ct);
        var countries = await db.Countries.AsNoTracking().ToListAsync(ct);

        var errors = new List<ImportRowError>();
        var imported = 0;
        for (var i = 1; i < rows.Count; i++)
        {
            var r = rows[i];
            if (r.All(string.IsNullOrWhiteSpace)) continue;
            string? Get(string name) { var idx = Col(name); return idx >= 0 && idx < r.Count && !string.IsNullOrWhiteSpace(r[idx]) ? r[idx].Trim() : null; }

            try
            {
                var e = new Employee
                {
                    FirstName = Get("first_name") ?? throw new BusinessRuleException("first_name wajib diisi."),
                    MiddleName = Get("middle_name") ?? string.Empty,
                    LastName = Get("last_name") ?? throw new BusinessRuleException("last_name wajib diisi."),
                    EmployeeId = Get("employee_id"),
                    OtherId = Get("other_id"),
                    DriverLicenseNumber = Get("driver's_license_no"),
                    DriverLicenseExpiry = Date(Get("license_expiry_date"), "license_expiry_date"),
                    Gender = Get("gender")?.ToLowerInvariant() switch
                    {
                        null => null, "male" => 1, "female" => 2,
                        var gv => throw new BusinessRuleException($"gender '{gv}' tidak valid (Male/Female)."),
                    },
                    MaritalStatus = Get("marital_status") is { } ms
                        ? (new[] { "Single", "Married", "Other" }.FirstOrDefault(x => x.Equals(ms, StringComparison.OrdinalIgnoreCase))
                           ?? throw new BusinessRuleException($"marital_status '{ms}' tidak valid (Single/Married/Other)."))
                        : null,
                    NationalityId = Get("nationality") is { } nat
                        ? (nationalities.FirstOrDefault(x => x.Name.Equals(nat, StringComparison.OrdinalIgnoreCase))?.Id
                           ?? throw new BusinessRuleException($"nationality '{nat}' tidak dikenal."))
                        : null,
                    Birthday = Date(Get("date_of_birth"), "date_of_birth"),
                    Street1 = Get("address_street_1"),
                    Street2 = Get("address_street_2"),
                    City = Get("city"),
                    Province = Get("state/province"),
                    ZipCode = Get("zip/postal_code"),
                    CountryCode = Get("country") is { } ctry
                        ? (countries.FirstOrDefault(x => x.DisplayName.Equals(ctry, StringComparison.OrdinalIgnoreCase)
                                                         || x.Name.Equals(ctry, StringComparison.OrdinalIgnoreCase)
                                                         || x.Code.Equals(ctry, StringComparison.OrdinalIgnoreCase))?.Code
                           ?? throw new BusinessRuleException($"country '{ctry}' tidak dikenal."))
                        : null,
                    HomeTelephone = Get("home_telephone"),
                    Mobile = Get("mobile"),
                    WorkTelephone = Get("work_telephone"),
                    WorkEmail = Email(Get("work_email"), "work_email"),
                    OtherEmail = Email(Get("other_email"), "other_email"),
                };
                if (e.FirstName.Length > 30 || e.LastName.Length > 30) throw new BusinessRuleException("Nama maksimal 30 karakter.");
                if (e.WorkEmail is not null && await db.Employees.AnyAsync(x => x.WorkEmail == e.WorkEmail || x.OtherEmail == e.WorkEmail, ct))
                    throw new BusinessRuleException($"work_email {e.WorkEmail} sudah dipakai.");

                await employees.CreateAsync(e, ct);
                imported++;
            }
            catch (BusinessRuleException ex)
            {
                errors.Add(new ImportRowError(i + 1, ex.Message));
                db.ChangeTracker.Clear(); // buang entity yang gagal disimpan
            }
        }
        return new ImportResult(imported, errors.Count, errors);
    }

    private static DateTime? Date(string? s, string field) =>
        s is null ? null
        : DateTime.TryParseExact(s, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var d) ? d
        : throw new BusinessRuleException($"{field} '{s}' harus berformat yyyy-mm-dd.");

    private static string? Email(string? s, string field) =>
        s is null || new System.ComponentModel.DataAnnotations.EmailAddressAttribute().IsValid(s) ? s
        : throw new BusinessRuleException($"{field} '{s}' tidak valid.");

    /// <summary>Parser CSV sederhana (RFC 4180: koma, tanda kutip ganda, baris baru di dalam kutip).</summary>
    public static List<List<string>> Parse(string text)
    {
        var rows = new List<List<string>>();
        var row = new List<string>();
        var field = new StringBuilder();
        var inQuotes = false;
        for (var i = 0; i < text.Length; i++)
        {
            var ch = text[i];
            if (inQuotes)
            {
                if (ch == '"')
                {
                    if (i + 1 < text.Length && text[i + 1] == '"') { field.Append('"'); i++; }
                    else inQuotes = false;
                }
                else field.Append(ch);
                continue;
            }
            switch (ch)
            {
                case '"': inQuotes = true; break;
                case ',': row.Add(field.ToString()); field.Clear(); break;
                case '\r': break;
                case '\n': row.Add(field.ToString()); field.Clear(); rows.Add(row); row = new List<string>(); break;
                default: field.Append(ch); break;
            }
        }
        if (field.Length > 0 || row.Count > 0) { row.Add(field.ToString()); rows.Add(row); }
        return rows;
    }
}
