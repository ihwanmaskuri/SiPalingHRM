using OrangeHRM.Core.Models;
using OrangeHRM.Core.Security;

namespace OrangeHRM.Core.Services;

/// <summary>Isi dashboard; widget bernilai null bila user tidak berhak (data group dashboard_*_widget).</summary>
public class DashboardData
{
    public DashboardStats? Stats { get; set; }
    public TimeAtWork? TimeAtWork { get; set; }
    public MyActions? MyActions { get; set; }
    public List<BuzzItem>? Buzz { get; set; }
    public List<OnLeaveToday>? OnLeaveToday { get; set; }
    public List<DistributionItem>? BySubunit { get; set; }
    public List<DistributionItem>? ByLocation { get; set; }
}

public interface IDashboardWidgets
{
    Task<DashboardData> BuildAsync(UserAccess access, CancellationToken ct = default);
}

/// <summary>Menyusun widget dashboard sesuai hak akses user (dipakai Web &amp; API).</summary>
public class DashboardWidgets(IDashboardService dashboard, IBuzzService buzz, IConfigService config) : IDashboardWidgets
{
    public const string ShowOnlyAccessibleKey = "dashboard.employees_on_leave_today.show_only_accessible";

    public async Task<DashboardData> BuildAsync(UserAccess access, CancellationToken ct = default)
    {
        var d = new DashboardData();
        if (access.IsAdmin) d.Stats = await dashboard.GetStatsAsync(ct);

        if (access.EmpNumber is int me && (await access.DataGroupAsync("dashboard_time_widget", null)).Read)
            d.TimeAtWork = await dashboard.GetTimeAtWorkAsync(me, ct: ct);

        d.MyActions = await dashboard.GetMyActionsAsync(access.EmpNumber, access.IsAdmin ? null : await access.SubordinatesAsync(), ct);

        if ((await access.DataGroupAsync("dashboard_buzz_widget", null)).Read && await access.CanAsync("viewBuzz"))
            d.Buzz = (await buzz.FeedAsync(access.EmpNumber, "recent", 1, 5, ct)).Items;

        if ((await access.DataGroupAsync("dashboard_leave_widget", null)).Read)
        {
            var onlyAccessible = await config.GetAsync(ShowOnlyAccessibleKey, ct) == "1";
            d.OnLeaveToday = await dashboard.GetEmployeesOnLeaveTodayAsync(onlyAccessible ? await access.VisibleEmployeesAsync(includeSelf: true) : null, ct: ct);
        }

        if ((await access.DataGroupAsync("dashboard_subunit_widget", null)).Read) d.BySubunit = await dashboard.GetSubunitDistributionAsync(ct);
        if ((await access.DataGroupAsync("dashboard_location_widget", null)).Read) d.ByLocation = await dashboard.GetLocationDistributionAsync(ct);
        return d;
    }
}
