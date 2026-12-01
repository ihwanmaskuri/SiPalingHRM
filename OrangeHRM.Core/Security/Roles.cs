namespace OrangeHRM.Core.Security;

/// <summary>Nama role sesuai tabel ohrm_user_role.</summary>
public static class Roles
{
    public const string Admin = "Admin";
    public const string Ess = "ESS";
    public const string Supervisor = "Supervisor";
    public const string ProjectAdmin = "ProjectAdmin";
    public const string Interviewer = "Interviewer";
    public const string HiringManager = "HiringManager";
    public const string Reviewer = "Reviewer";
}

[Flags]
public enum ScreenAccess
{
    None = 0,
    Read = 1,
    Create = 2,
    Update = 4,
    Delete = 8,
}

/// <summary>Hak CRUD hasil gabungan (OR) dari semua role user.</summary>
public readonly record struct CrudPermission(bool Read, bool Create, bool Update, bool Delete)
{
    public static readonly CrudPermission None = new(false, false, false, false);

    public CrudPermission Or(CrudPermission o) =>
        new(Read || o.Read, Create || o.Create, Update || o.Update, Delete || o.Delete);

    public bool Allows(ScreenAccess access) =>
        (!access.HasFlag(ScreenAccess.Read) || Read) &&
        (!access.HasFlag(ScreenAccess.Create) || Create) &&
        (!access.HasFlag(ScreenAccess.Update) || Update) &&
        (!access.HasFlag(ScreenAccess.Delete) || Delete);

    public bool Any => Read || Create || Update || Delete;
}
