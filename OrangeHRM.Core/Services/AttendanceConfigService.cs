using Microsoft.EntityFrameworkCore;
using OrangeHRM.Data;
using OrangeHRM.Entities;

namespace OrangeHRM.Core.Services;

/// <param name="UserCanChangeCurrentTime">Employee boleh mengubah jam saat punch in/out.</param>
/// <param name="UserCanModify">Employee boleh edit/hapus record attendance miliknya.</param>
/// <param name="SupervisorCanModify">Supervisor boleh tambah/edit/hapus record attendance bawahan.</param>
public record AttendanceConfig(bool UserCanChangeCurrentTime, bool UserCanModify, bool SupervisorCanModify);

public interface IAttendanceConfigService
{
    Task<AttendanceConfig> GetAsync(CancellationToken ct = default);
    Task SaveAsync(AttendanceConfig config, CancellationToken ct = default);
}

/// <summary>
/// Sama dengan OrangeHRM PHP (AttendanceService::enable/disable...Configuration): setiap opsi = sekumpulan baris
/// di ohrm_workflow_state_machine workflow 1. Baris pertama tiap grup dipakai sebagai penanda aktif.
/// </summary>
public class AttendanceConfigService(OrangeHRMContext db) : IAttendanceConfigService
{
    public const string Ess = "ESS USER", Supervisor = "SUPERVISOR";
    private const string Initial = "INITIAL", In = AttendanceRecord.StatePunchedIn, Out = AttendanceRecord.StatePunchedOut, Na = "N/A";
    // action: 2 edit punch in, 3 edit punch out, 5 proxy punch in, 6 proxy punch out, 7 delete, 8 edit punch time
    private record Rule(string State, string Role, string Action, string Result);

    private static readonly Rule[] ChangeTime = { new(Initial, Ess, "8", Initial), new(In, Ess, "8", In) };
    private static readonly Rule[] UserModify =
    {
        new(In, Ess, "2", In), new(Out, Ess, "3", Out), new(Out, Ess, "2", Out), new(In, Ess, "7", Na), new(Out, Ess, "7", Na),
    };
    private static readonly Rule[] SupervisorModify =
    {
        new(In, Supervisor, "2", In), new(Out, Supervisor, "2", Out), new(Out, Supervisor, "3", Out),
        new(In, Supervisor, "7", Na), new(Out, Supervisor, "7", Na), new(Initial, Supervisor, "5", In), new(In, Supervisor, "6", Out),
    };

    public async Task<AttendanceConfig> GetAsync(CancellationToken ct = default)
    {
        var rows = await db.WorkflowStateMachines.AsNoTracking().Where(w => w.Workflow == WorkflowStateMachine.FlowAttendance)
            .Select(w => new Rule(w.State, w.Role, w.Action, w.ResultingState)).ToListAsync(ct);
        var set = rows.ToHashSet();
        return new AttendanceConfig(set.Contains(ChangeTime[0]), set.Contains(UserModify[0]), set.Contains(SupervisorModify[0]));
    }

    public async Task SaveAsync(AttendanceConfig config, CancellationToken ct = default)
    {
        var existing = await db.WorkflowStateMachines.Where(w => w.Workflow == WorkflowStateMachine.FlowAttendance).ToListAsync(ct);
        Apply(existing, ChangeTime, config.UserCanChangeCurrentTime);
        Apply(existing, UserModify, config.UserCanModify);
        Apply(existing, SupervisorModify, config.SupervisorCanModify);
        await db.SaveChangesAsync(ct);
    }

    private void Apply(List<WorkflowStateMachine> existing, Rule[] rules, bool enable)
    {
        foreach (var r in rules)
        {
            var match = existing.Where(w => w.State == r.State && w.Role == r.Role && w.Action == r.Action && w.ResultingState == r.Result).ToList();
            if (enable && match.Count == 0)
                db.WorkflowStateMachines.Add(new WorkflowStateMachine
                {
                    Workflow = WorkflowStateMachine.FlowAttendance, State = r.State, Role = r.Role, Action = r.Action, ResultingState = r.Result,
                });
            else if (!enable && match.Count > 0)
                db.WorkflowStateMachines.RemoveRange(match);
        }
    }
}
