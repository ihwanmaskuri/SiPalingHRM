using System.Globalization;
using System.Text;
using Microsoft.EntityFrameworkCore;
using OrangeHRM.Data;
using OrangeHRM.Entities;

namespace OrangeHRM.Core.Services;

/// <summary>Kriteria (filter) laporan PIM — kompatibel dengan ohrm_filter_field group 3.</summary>
public class PimReportCriteria
{
    /// <summary>current | past | all (filter "include", id 22).</summary>
    public string Include { get; set; } = "current";
    public int? EmpNumber { get; set; }          // 8
    public int? PayGradeId { get; set; }         // 9
    public int? EducationId { get; set; }        // 10
    public int? EmploymentStatusId { get; set; } // 11
    public int? ServiceFrom { get; set; }        // 12 (tahun)
    public int? ServiceTo { get; set; }
    public DateTime? JoinedFrom { get; set; }    // 13
    public DateTime? JoinedTo { get; set; }
    public int? JobTitleId { get; set; }         // 14
    public int? LanguageId { get; set; }         // 15
    public int? SkillId { get; set; }            // 16
    public int? AgeFrom { get; set; }            // 17 (tahun)
    public int? AgeTo { get; set; }
    public int? SubunitId { get; set; }          // 18 (termasuk sub-unit di bawahnya)
    public short? Gender { get; set; }           // 19
    public int? LocationId { get; set; }         // 20
}

public record PimReportColumnGroup(string Name, IReadOnlyList<string> Columns);
public record PimReportResult(string Title, IReadOnlyList<PimReportColumnGroup> Header, IReadOnlyList<IReadOnlyList<string>> Rows)
{
    public IEnumerable<string> FlatHeader => Header.SelectMany(g => g.Columns.Select(c => Header.Count > 1 ? $"{g.Name} - {c}" : c));
}

public record PimReportDefinition(long Id, string Name, IReadOnlyList<long> FieldIds, IReadOnlyList<int> GroupIdsWithHeader, PimReportCriteria Criteria);

public interface IPimReportService
{
    Task<List<Report>> GetReportsAsync(CancellationToken ct = default);
    Task<PimReportDefinition?> GetDefinitionAsync(long id, CancellationToken ct = default);
    Task<Report> SaveDefinitionAsync(PimReportDefinition def, CancellationToken ct = default);
    Task<bool> DeleteAsync(long id, CancellationToken ct = default);

    /// <summary>Jalankan laporan. dateFormat = format .NET (dari Localization).</summary>
    Task<PimReportResult> RunAsync(PimReportDefinition def, string dateFormat, CancellationToken ct = default);
}

public class PimReportService(OrangeHRMContext db, IOrganizationService org) : IPimReportService
{
    public const int MaxRows = 5000;

    public Task<List<Report>> GetReportsAsync(CancellationToken ct = default) =>
        db.Reports.AsNoTracking().Where(r => r.ReportGroupId == Report.PimReportGroup && r.Type == Report.PimType)
            .OrderBy(r => r.Name).ToListAsync(ct);

    public async Task<PimReportDefinition?> GetDefinitionAsync(long id, CancellationToken ct = default)
    {
        var r = await db.Reports.AsNoTracking()
            .Include(x => x.DisplayFields).Include(x => x.DisplayFieldGroups).Include(x => x.FilterFields)
            .FirstOrDefaultAsync(x => x.Id == id && x.ReportGroupId == Report.PimReportGroup, ct);
        if (r is null) return null;

        var c = new PimReportCriteria { Include = "all" };
        foreach (var f in r.FilterFields)
        {
            int? I(string? v) => int.TryParse(v, out var n) ? n : null;
            DateTime? Dt(string? v) => DateTime.TryParse(v, CultureInfo.InvariantCulture, DateTimeStyles.None, out var d) ? d : null;
            switch (f.FilterFieldId)
            {
                case 8: c.EmpNumber = I(f.Value1); break;
                case 9: c.PayGradeId = I(f.Value1); break;
                case 10: c.EducationId = I(f.Value1); break;
                case 11: c.EmploymentStatusId = I(f.Value1); break;
                case 12: c.ServiceFrom = I(f.Value1); c.ServiceTo = I(f.Value2); break;
                case 13: c.JoinedFrom = Dt(f.Value1); c.JoinedTo = Dt(f.Value2); break;
                case 14: c.JobTitleId = I(f.Value1); break;
                case 15: c.LanguageId = I(f.Value1); break;
                case 16: c.SkillId = I(f.Value1); break;
                case 17: c.AgeFrom = I(f.Value1); c.AgeTo = I(f.Value2); break;
                case 18: c.SubunitId = I(f.Value1); break;
                case 19: c.Gender = short.TryParse(f.Value1, out var g) ? g : null; break;
                case 20: c.LocationId = I(f.Value1); break;
                case 22: c.Include = f.WhereCondition switch { "isNull" => "current", "isNotNull" => "past", _ => "all" }; break;
            }
        }
        return new PimReportDefinition(r.Id, r.Name,
            r.DisplayFields.OrderBy(x => x.Id).Select(x => x.DisplayFieldId).Where(PimReportCatalog.ById.ContainsKey).Distinct().ToList(),
            r.DisplayFieldGroups.Select(x => (int)x.DisplayFieldGroupId).Distinct().ToList(), c);
    }

    public async Task<Report> SaveDefinitionAsync(PimReportDefinition def, CancellationToken ct = default)
    {
        var name = (def.Name ?? "").Trim();
        if (name.Length is 0 or > 255) throw new BusinessRuleException("Nama laporan wajib diisi.");
        var fields = def.FieldIds.Where(PimReportCatalog.ById.ContainsKey).Distinct().ToList();
        if (fields.Count == 0) throw new BusinessRuleException("Pilih minimal satu kolom.");
        if (await db.Reports.AnyAsync(r => r.Name == name && r.Id != def.Id && r.ReportGroupId == Report.PimReportGroup, ct))
            throw new BusinessRuleException($"Laporan '{name}' sudah ada.");

        Report report;
        if (def.Id == 0)
        {
            report = new Report { ReportGroupId = Report.PimReportGroup, Type = Report.PimType, UseFilterField = true };
            db.Reports.Add(report);
        }
        else
        {
            report = await db.Reports.Include(x => x.DisplayFields).Include(x => x.DisplayFieldGroups).Include(x => x.FilterFields)
                         .FirstOrDefaultAsync(x => x.Id == def.Id && x.ReportGroupId == Report.PimReportGroup && x.Type == Report.PimType, ct)
                     ?? throw new BusinessRuleException("Laporan tidak ditemukan.");
            db.SelectedDisplayFields.RemoveRange(report.DisplayFields);
            db.SelectedDisplayFieldGroups.RemoveRange(report.DisplayFieldGroups);
            db.SelectedFilterFields.RemoveRange(report.FilterFields);
            report.DisplayFields.Clear(); report.DisplayFieldGroups.Clear(); report.FilterFields.Clear();
        }
        report.Name = name;
        foreach (var f in fields) report.DisplayFields.Add(new SelectedDisplayField { DisplayFieldId = f });
        var usedGroups = fields.Select(f => PimReportCatalog.ById[f].GroupId).Distinct().ToHashSet();
        foreach (var g in def.GroupIdsWithHeader.Where(usedGroups.Contains).Distinct())
            report.DisplayFieldGroups.Add(new SelectedDisplayFieldGroup { DisplayFieldGroupId = g });

        var c = def.Criteria;
        var order = 1;
        void Add(long id, string? v1, string? v2 = null, string? cond = "eq")
        {
            if (v1 is null && v2 is null && id != 22) return;
            report.FilterFields.Add(new SelectedFilterField { FilterFieldId = id, Order = order++, Value1 = v1, Value2 = v2, WhereCondition = cond, Type = "Predefined" });
        }
        string? S(int? v) => v?.ToString(CultureInfo.InvariantCulture);
        Add(22, null, null, c.Include switch { "current" => "isNull", "past" => "isNotNull", _ => null });
        Add(8, S(c.EmpNumber)); Add(9, S(c.PayGradeId)); Add(10, S(c.EducationId)); Add(11, S(c.EmploymentStatusId));
        Add(12, S(c.ServiceFrom), S(c.ServiceTo), "between");
        Add(13, c.JoinedFrom?.ToString("yyyy-MM-dd"), c.JoinedTo?.ToString("yyyy-MM-dd"), "between");
        Add(14, S(c.JobTitleId)); Add(15, S(c.LanguageId)); Add(16, S(c.SkillId));
        Add(17, S(c.AgeFrom), S(c.AgeTo), "between");
        Add(18, S(c.SubunitId)); Add(19, c.Gender?.ToString(CultureInfo.InvariantCulture)); Add(20, S(c.LocationId));

        await db.SaveChangesAsync(ct);
        return report;
    }

    public async Task<bool> DeleteAsync(long id, CancellationToken ct = default)
    {
        var r = await db.Reports.Include(x => x.DisplayFields).Include(x => x.DisplayFieldGroups).Include(x => x.FilterFields)
            .FirstOrDefaultAsync(x => x.Id == id && x.ReportGroupId == Report.PimReportGroup && x.Type == Report.PimType, ct);
        if (r is null) return false;
        db.SelectedDisplayFields.RemoveRange(r.DisplayFields);
        db.SelectedDisplayFieldGroups.RemoveRange(r.DisplayFieldGroups);
        db.SelectedFilterFields.RemoveRange(r.FilterFields);
        db.Reports.Remove(r);
        await db.SaveChangesAsync(ct);
        return true;
    }

    public async Task<PimReportResult> RunAsync(PimReportDefinition def, string dateFormat, CancellationToken ct = default)
    {
        var fields = def.FieldIds.Where(PimReportCatalog.ById.ContainsKey).Select(id => PimReportCatalog.ById[id])
            .OrderBy(f => GroupOrder(f.GroupId)).ThenBy(f => IndexOf(f)).ToList();
        if (fields.Count == 0) throw new BusinessRuleException("Laporan tidak memiliki kolom.");

        var rows = await LoadRowsAsync(def.Criteria, fields.Select(f => f.GroupId).ToHashSet(), ct);
        string Fmt(DateTime? d) => d?.ToString(dateFormat, CultureInfo.InvariantCulture) ?? "";

        var header = fields.GroupBy(f => f.GroupId)
            .Select(g => new PimReportColumnGroup(PimReportCatalog.Groups.First(x => x.Id == g.Key).Name, g.Select(f => f.Label).ToList()))
            .ToList();
        var data = rows.Select(r => (IReadOnlyList<string>)fields
                .Select(f => string.Join("\n", f.Values(r, Fmt).Select(v => v ?? "")).TrimEnd('\n'))
                .ToList())
            .ToList();
        return new PimReportResult(def.Name, header, data);
    }

    private static int GroupOrder(int groupId) => groupId;
    private static int IndexOf(PimReportField f) => PimReportCatalog.Fields.ToList().IndexOf(f);

    private async Task<List<PimReportRow>> LoadRowsAsync(PimReportCriteria c, HashSet<int> groups, CancellationToken ct)
    {
        var q = db.Employees.AsNoTracking().Where(e => e.PurgedAt == null);
        q = c.Include switch
        {
            "past" => q.Where(e => e.TerminationId != null),
            "all" => q,
            _ => q.Where(e => e.TerminationId == null),
        };
        if (c.EmpNumber is int en) q = q.Where(e => e.EmpNumber == en);
        if (c.EmploymentStatusId is int es) q = q.Where(e => e.EmploymentStatusId == es);
        if (c.JobTitleId is int jt) q = q.Where(e => e.JobTitleId == jt);
        if (c.Gender is short g) q = q.Where(e => e.Gender == g);
        if (c.JoinedFrom is DateTime jf) q = q.Where(e => e.JoinedDate >= jf);
        if (c.JoinedTo is DateTime jto) q = q.Where(e => e.JoinedDate <= jto);
        if (c.SubunitId is int su)
        {
            var tree = await org.GetSubunitTreeAsync(ct);
            var ids = Descendants(tree, su).Append(su).ToList();
            q = q.Where(e => e.SubunitId != null && ids.Contains(e.SubunitId.Value));
        }
        if (c.LocationId is int loc) q = q.Where(e => db.EmpLocations.Any(l => l.EmpNumber == e.EmpNumber && l.LocationId == loc));
        if (c.PayGradeId is int pg) q = q.Where(e => db.EmpBasicSalaries.Any(s => s.EmpNumber == e.EmpNumber && s.PayGradeId == pg));
        if (c.EducationId is int ed) q = q.Where(e => db.EmpEducations.Any(x => x.EmpNumber == e.EmpNumber && x.EducationId == ed));
        if (c.LanguageId is int la) q = q.Where(e => db.EmpLanguages.Any(x => x.EmpNumber == e.EmpNumber && x.LanguageId == la));
        if (c.SkillId is int sk) q = q.Where(e => db.EmpSkills.Any(x => x.EmpNumber == e.EmpNumber && x.SkillId == sk));

        var employees = await q.OrderBy(e => e.FirstName).ThenBy(e => e.LastName).Take(MaxRows + 1).ToListAsync(ct);
        if (employees.Count > MaxRows) throw new BusinessRuleException($"Hasil lebih dari {MaxRows} employee; persempit filter.");

        var today = DateTime.Today;
        static int Years(DateTime from, DateTime to) => to.Year - from.Year - (to.DayOfYear < from.DayOfYear ? 1 : 0);
        if (c.AgeFrom.HasValue || c.AgeTo.HasValue)
            employees = employees.Where(e => e.Birthday is { } b && (c.AgeFrom is null || Years(b, today) >= c.AgeFrom) && (c.AgeTo is null || Years(b, today) <= c.AgeTo)).ToList();
        if (c.ServiceFrom.HasValue || c.ServiceTo.HasValue)
            employees = employees.Where(e => e.JoinedDate is { } j && (c.ServiceFrom is null || Years(j, today) >= c.ServiceFrom) && (c.ServiceTo is null || Years(j, today) <= c.ServiceTo)).ToList();

        var ids2 = employees.Select(e => e.EmpNumber).ToList();
        async Task<Dictionary<int, List<T>>> ByEmp<T>(IQueryable<T> query, Func<T, int> key) =>
            (await query.ToListAsync(ct)).GroupBy(key).ToDictionary(x => x.Key, x => x.ToList());

        // Lookup kecil
        var nationalities = await db.Nationalities.AsNoTracking().ToDictionaryAsync(x => x.Id, x => x.Name, ct);
        var jobTitles = await db.JobTitles.AsNoTracking().ToDictionaryAsync(x => x.Id, x => x.Title, ct);
        var statuses = await db.EmploymentStatuses.AsNoTracking().ToDictionaryAsync(x => x.Id, x => x.Name, ct);
        var categories = await db.JobCategories.AsNoTracking().ToDictionaryAsync(x => x.Id, x => x.Name, ct);
        var subunits = await db.Subunits.AsNoTracking().ToDictionaryAsync(x => x.Id, x => x.Name, ct);
        var countries = await db.Countries.AsNoTracking().ToDictionaryAsync(x => x.Code, x => x.DisplayName, ct);

        var locations = groups.Contains(6)
            ? await (from l in db.EmpLocations.AsNoTracking() join loc2 in db.Locations.AsNoTracking() on l.LocationId equals loc2.Id
                     where ids2.Contains(l.EmpNumber) select new { l.EmpNumber, loc2.Name }).ToListAsync(ct)
            : new();
        var contracts = groups.Contains(6) ? await ByEmp(db.EmpContracts.AsNoTracking().Where(x => ids2.Contains(x.EmpNumber)), x => x.EmpNumber) : new();
        var terminationIds = employees.Where(e => e.TerminationId != null).Select(e => e.TerminationId!.Value).ToList();
        var terminations = groups.Contains(6)
            ? await db.EmpTerminations.AsNoTracking().Include(t => t.Reason).Where(t => terminationIds.Contains(t.Id)).ToDictionaryAsync(t => t.Id, ct)
            : new();

        var emergency = groups.Contains(3) ? await ByEmp(db.EmergencyContacts.AsNoTracking().Where(x => ids2.Contains(x.EmpNumber)).OrderBy(x => x.SeqNo), x => x.EmpNumber) : new();
        var dependents = groups.Contains(4) ? await ByEmp(db.Dependents.AsNoTracking().Where(x => ids2.Contains(x.EmpNumber)).OrderBy(x => x.SeqNo), x => x.EmpNumber) : new();
        var immigration = groups.Contains(5) ? await ByEmp(db.ImmigrationRecords.AsNoTracking().Where(x => ids2.Contains(x.EmpNumber)).OrderBy(x => x.SeqNo), x => x.EmpNumber) : new();
        var work = groups.Contains(10) ? await ByEmp(db.WorkExperiences.AsNoTracking().Where(x => ids2.Contains(x.EmpNumber)).OrderBy(x => x.SeqNo), x => x.EmpNumber) : new();
        var education = groups.Contains(11) ? await ByEmp(db.EmpEducations.AsNoTracking().Include(x => x.Education).Where(x => ids2.Contains(x.EmpNumber)), x => x.EmpNumber) : new();
        var skills = groups.Contains(12) ? await ByEmp(db.EmpSkills.AsNoTracking().Include(x => x.Skill).Where(x => ids2.Contains(x.EmpNumber)), x => x.EmpNumber) : new();
        var languages = groups.Contains(13) ? await ByEmp(db.EmpLanguages.AsNoTracking().Include(x => x.Language).Where(x => ids2.Contains(x.EmpNumber)), x => x.EmpNumber) : new();
        var licenses = groups.Contains(14) ? await ByEmp(db.EmpLicenses.AsNoTracking().Include(x => x.License).Where(x => ids2.Contains(x.EmpNumber)), x => x.EmpNumber) : new();
        var memberships = groups.Contains(15) ? await ByEmp(db.EmpMemberships.AsNoTracking().Include(x => x.Membership).Where(x => ids2.Contains(x.EmpNumber)), x => x.EmpNumber) : new();
        var salaries = groups.Contains(7)
            ? await ByEmp(db.EmpBasicSalaries.AsNoTracking().Include(x => x.PayPeriod).Include(x => x.Currency).Include(x => x.DirectDebit)
                .Where(x => ids2.Contains(x.EmpNumber)), x => x.EmpNumber)
            : new();
        var payGrades = groups.Contains(7) ? await db.PayGrades.AsNoTracking().ToDictionaryAsync(x => x.Id, x => x.Name, ct) : new();

        var reportTo = groups.Contains(8) || groups.Contains(9)
            ? await db.EmpReportTos.AsNoTracking().Where(r => ids2.Contains(r.SupervisorEmpNumber) || ids2.Contains(r.SubordinateEmpNumber)).ToListAsync(ct)
            : new();
        var peopleIds = reportTo.SelectMany(r => new[] { r.SupervisorEmpNumber, r.SubordinateEmpNumber }).Distinct().ToList();
        Dictionary<int, (string F, string L)> people = peopleIds.Count == 0 ? new()
            : (await db.Employees.AsNoTracking().Where(e => peopleIds.Contains(e.EmpNumber)).Select(e => new { e.EmpNumber, e.FirstName, e.LastName }).ToListAsync(ct))
                .ToDictionary(e => e.EmpNumber, e => (F: e.FirstName, L: e.LastName));
        var methods = await db.ReportingMethods.AsNoTracking().ToDictionaryAsync(m => m.Id, m => m.Name, ct);

        ReportToPerson Person(int emp, int method) =>
            new(people.GetValueOrDefault(emp).F ?? "", people.GetValueOrDefault(emp).L ?? "", methods.GetValueOrDefault(method) ?? "");

        return employees.Select(e => new PimReportRow
        {
            Employee = e,
            NationalityName = e.NationalityId is int n ? nationalities.GetValueOrDefault(n) : null,
            JobTitle = e.JobTitleId is int j ? jobTitles.GetValueOrDefault(j) : null,
            EmploymentStatus = e.EmploymentStatusId is int s ? statuses.GetValueOrDefault(s) : null,
            JobCategory = e.JobCategoryId is int cat ? categories.GetValueOrDefault(cat) : null,
            Subunit = e.SubunitId is int u ? subunits.GetValueOrDefault(u) : null,
            CountryName = e.CountryCode is { } cc ? countries.GetValueOrDefault(cc) : null,
            Location = locations.FirstOrDefault(l => l.EmpNumber == e.EmpNumber)?.Name,
            Contract = contracts.GetValueOrDefault(e.EmpNumber)?.OrderByDescending(x => x.SeqNo).FirstOrDefault(),
            Termination = e.TerminationId is int t ? terminations.GetValueOrDefault(t) : null,
            TerminationReason = e.TerminationId is int t2 ? terminations.GetValueOrDefault(t2)?.Reason?.Name : null,
            Emergency = emergency.GetValueOrDefault(e.EmpNumber) ?? new(),
            Dependents = dependents.GetValueOrDefault(e.EmpNumber) ?? new(),
            Immigration = immigration.GetValueOrDefault(e.EmpNumber) ?? new(),
            Work = work.GetValueOrDefault(e.EmpNumber) ?? new(),
            Education = (education.GetValueOrDefault(e.EmpNumber) ?? new()).Select(x => new EducationItem(x, x.Education?.Name)).ToList(),
            Skills = (skills.GetValueOrDefault(e.EmpNumber) ?? new()).Select(x => new NamedItem<EmpSkill>(x, x.Skill?.Name)).ToList(),
            Languages = (languages.GetValueOrDefault(e.EmpNumber) ?? new()).Select(x => new NamedItem<EmpLanguage>(x, x.Language?.Name)).ToList(),
            Licenses = (licenses.GetValueOrDefault(e.EmpNumber) ?? new()).Select(x => new NamedItem<EmpLicense>(x, x.License?.Name)).ToList(),
            Memberships = (memberships.GetValueOrDefault(e.EmpNumber) ?? new()).Select(x => new NamedItem<EmpMembership>(x, x.Membership?.Name)).ToList(),
            Salaries = (salaries.GetValueOrDefault(e.EmpNumber) ?? new()).Select(x => new SalaryItem(x,
                x.PayGradeId is int p ? payGrades.GetValueOrDefault(p) : null, x.PayPeriod?.Name, x.Currency?.CurrencyName, x.DirectDebit)).ToList(),
            Subordinates = reportTo.Where(r => r.SupervisorEmpNumber == e.EmpNumber).Select(r => Person(r.SubordinateEmpNumber, r.ReportingMode)).ToList(),
            Supervisors = reportTo.Where(r => r.SubordinateEmpNumber == e.EmpNumber).Select(r => Person(r.SupervisorEmpNumber, r.ReportingMode)).ToList(),
        }).ToList();
    }

    private static IEnumerable<int> Descendants(IReadOnlyList<SubunitNode> tree, int id)
    {
        var children = tree.Where(n => n.ParentId == id).Select(n => n.Id).ToList();
        return children.Concat(children.SelectMany(c => Descendants(tree, c)));
    }
}

/// <summary>Ekspor CSV (UTF-8 dengan BOM agar terbaca benar di Excel).</summary>
public static class CsvExport
{
    public static byte[] Build(IEnumerable<string> header, IEnumerable<IEnumerable<string?>> rows)
    {
        var sb = new StringBuilder();
        void Line(IEnumerable<string?> cells) => sb.Append(string.Join(",", cells.Select(Escape))).Append("\r\n");
        Line(header);
        foreach (var r in rows) Line(r);
        return Encoding.UTF8.GetPreamble().Concat(Encoding.UTF8.GetBytes(sb.ToString())).ToArray();
    }

    /// <summary>Kutip bila perlu; nilai yang diawali =,+,-,@ diberi apostrof (mencegah CSV/formula injection di Excel).</summary>
    public static string Escape(string? v)
    {
        var s = v ?? "";
        if (s.Length > 0 && "=+-@\t\r".Contains(s[0])) s = "'" + s;
        return s.IndexOfAny(new[] { ',', '"', '\n', '\r' }) >= 0 ? "\"" + s.Replace("\"", "\"\"") + "\"" : s;
    }
}
