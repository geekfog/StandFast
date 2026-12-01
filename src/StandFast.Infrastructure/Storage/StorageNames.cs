using StandFast.Domain.Enums;

namespace StandFast.Infrastructure.Storage;

/// <summary>Logical table names. Combined with the configured prefix by <see cref="TableClientProvider"/>; nothing else builds a table name.</summary>
public static class StorageNames
{
    public const string People = "People";
    public const string PersonPhotos = "PersonPhotos";
    public const string Standups = "Standups";
    public const string StandupMembers = "StandupMembers";
    public const string StandupLeaders = "StandupLeaders";
    public const string StandupGuests = "StandupGuests";
    public const string StandupMeetings = "StandupMeetings";
    public const string StandupEntries = "StandupEntries";
    public const string Sprints = "Sprints";
    public const string PersonDaysOff = "PersonDaysOff";
    public const string Holidays = "Holidays";
    public const string TaskStates = "TaskStates";
    public const string Tasks = "Tasks";
    public const string TaskImages = "TaskImages";
    public const string OrganizationSettings = "OrganizationSettings";
    public const string UserPreferences = "UserPreferences";
    public const string AuditLog = "AuditLog";

    /// <summary>
    /// The tables holding application data, in the order a backup writes them and a restore replaces them. <see cref="AuditLog"/> is deliberately
    /// absent: Serilog owns it, it is the append-only record of who did what, and restoring an older copy over it would erase the trail that
    /// explains the restore itself. <see cref="UserPreferences"/> is absent for a related reason: it belongs to the people using the app rather
    /// than to the board data, so restoring last month's copy of the board leaves everyone's own settings alone.
    /// </summary>
    public static readonly IReadOnlyList<string> DataTables = [People, PersonPhotos, PersonDaysOff, Standups, StandupMembers, StandupLeaders, StandupGuests, StandupMeetings, StandupEntries, Sprints, Holidays, TaskStates, Tasks, TaskImages, OrganizationSettings];

    /// <summary>Every table the app creates. Tests clean up from this list, so a table added above is never left behind.</summary>
    public static readonly IReadOnlyList<string> AllTables = [.. DataTables, UserPreferences, AuditLog];

    /// <summary>
    /// The table holding one roster role's memberships. Each role gets its own table rather than a column, so the rows keep the person id as their
    /// whole row key and one person can hold several roles on the same standup.
    /// </summary>
    public static string MemberTable(RosterRole role) => role switch
    {
        RosterRole.Leader => StandupLeaders,
        RosterRole.Guest => StandupGuests,
        _ => StandupMembers,
    };
}
