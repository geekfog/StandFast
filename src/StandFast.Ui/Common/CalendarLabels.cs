using MudBlazor;
using StandFast.Application.Dtos;
using StandFast.Domain.Common;
using StandFast.Domain.Enums;

namespace StandFast.Ui.Common;

/// <summary>Wording and icons for the Organization screen, holidays, sprints, and days off, so the screens that manage them and the board that shows them agree.</summary>
public static class CalendarLabels
{
    public const string Organization = "Organization";
    public const string Holidays = "Holidays";
    public const string Sprints = "Sprints";
    public const string DaysOff = "Days off";
    public const string Settings = "Settings";
    public const string StartDate = "Start";
    public const string EndDate = "End";

    /// <summary>The organization setting that lists the reader's own card, the one with the star, first in the board sections it is turned on for.</summary>
    public const string SelfFirstOnBoard = "List the starred person first in these board sections";

    public const string SelfFirstOnBoardDescription =
        "In each section checked, every signed-in user's own card, the one marked with a star, is listed first. In each section left unchecked, it keeps its sorted place.";

    public const string OrganizationIcon = Icons.Material.Filled.CorporateFare;
    public const string HolidayIcon = Icons.Material.Filled.Celebration;
    public const string SprintIcon = Icons.Material.Filled.DirectionsRun;
    public const string DaysOffIcon = Icons.Material.Filled.EventBusy;
    public const string SprintNoteIcon = Icons.Material.Filled.StickyNote2;
    public const string SettingsIcon = Icons.Material.Filled.Settings;

    /// <summary>The sprint dialog's views: the form and table, the schedule laid out along the calendar, and adding many sprints from comma-separated text.</summary>
    public const string BasicView = "Basic";
    public const string AdvancedView = "Advanced";
    public const string BulkView = "Bulk add";
    public const string BasicViewIcon = Icons.Material.Filled.ViewList;
    public const string AdvancedViewIcon = Icons.Material.Filled.ViewTimeline;
    public const string BulkViewIcon = Icons.Material.Filled.PlaylistAdd;

    public const string SprintNote = "Note";
    public const string SprintNoteHint = "Optional, shown on the board.";
    public const string SprintLeader = "Sprint leader";
    public const string SprintLeaderHint = "Leads each date of the sprint once marked as here, unless someone else already leads it.";

    /// <summary>Names a sprint leader who is no longer active on the standup's rosters, so the picker still shows who was chosen.</summary>
    public const string FormerMember = "Former member";

    public const string BulkInputLabel = "Sprints as CSV";
    public const string BulkNoRows = "Enter one sprint per line to see what will be added.";

    /// <summary>How the bulk-add text is laid out, from the columns and date forms the reader accepts.</summary>
    public static string BulkInstructions(IReadOnlyList<string> columns, IReadOnlyList<string> dateFormats) =>
        $"One sprint per line: {string.Join(", ", columns)}. The leader and note are optional; the leader is an active member's name or email, and the note may use markdown. Dates are {string.Join(" or ", dateFormats)}. "
        + "Wrap a value in double quotes when it holds a comma or a line break. A first line naming the columns is skipped.";

    public static string BulkAdd(int count) => count == 0 ? "Add sprints" : $"Add {Plural(count, "sprint")}";

    public static string BulkAdded(int count) => $"{Plural(count, "sprint")} added.";

    public const string ScheduleTodayIcon = Icons.Material.Filled.Today;
    public const string ScheduleToday = "Today";
    public const string ScheduleSelectPrompt = "Select a sprint to move it or change its length.";
    public const string ScheduleMove = "Move";
    public const string ScheduleLength = "Length";
    public const string DiscardScheduleTitle = "Discard changes";
    public const string DiscardSchedulePrompt = "Discard the schedule changes that have not been saved?";

    /// <summary>The schedule view's move and length buttons, each a number of days with its label and icon. Later sprints move along with every one.</summary>
    public static readonly IReadOnlyList<(int Days, string Label, string Icon)> ScheduleMoves =
    [
        (-MeetingCalendar.DaysPerWeek, "Move a week earlier", Icons.Material.Filled.KeyboardDoubleArrowLeft),
        (-1, "Move a day earlier", Icons.Material.Filled.ChevronLeft),
        (1, "Move a day later", Icons.Material.Filled.ChevronRight),
        (MeetingCalendar.DaysPerWeek, "Move a week later", Icons.Material.Filled.KeyboardDoubleArrowRight),
    ];

    public static readonly IReadOnlyList<(int Days, string Label, string Icon)> ScheduleStretches =
    [
        (-1, "End a day earlier", Icons.Material.Filled.Remove),
        (1, "End a day later", Icons.Material.Filled.Add),
    ];

    /// <summary>The sprint form's offer to keep later sprints in step when a sprint's end date moves.</summary>
    public static string MoveLaterSprints(int count, int days) =>
        $"Also move {TheSprints(count, "later sprint")} {((decimal)Math.Abs(days)).ToDayCount()} {(days > 0 ? "later" : "earlier")}";

    /// <summary>What the schedule view's moves apply to, so it is clear the sprints after the selected one go with it.</summary>
    public static string ScheduleMoveScope(string name, int laterCount) =>
        laterCount == 0 ? $"Moves {name}." : $"Moves {name} and {TheSprints(laterCount, "sprint")} after it.";

    public static string SprintsChanged(int count) => $"{Plural(count, "sprint")} changed";

    /// <summary>A sprint's length in calendar days, both ends included.</summary>
    public static string SprintLength(DateOnly start, DateOnly end) => ((decimal)(end.DayNumber - start.DayNumber + 1)).ToDayCount();

    private static string Plural(int count, string noun) => $"{count} {noun}{(count == 1 ? string.Empty : "s")}";

    /// <summary>Refers to a known set of sprints: "the later sprint" for one, "the 3 later sprints" for more.</summary>
    private static string TheSprints(int count, string noun) => count == 1 ? $"the {noun}" : $"the {Plural(count, noun)}";

    public static string Duration(HolidayDuration duration) => duration == HolidayDuration.HalfDay ? "Half day" : "Full day";

    /// <summary>A date range as one label, or a single date when it starts and ends on the same day.</summary>
    public static string Range(DateOnly start, DateOnly end) =>
        start == end ? start.ToString(UiFormats.ShortDate) : $"{start.ToString(UiFormats.ShortDate)} – {end.ToString(UiFormats.ShortDate)}";

    /// <summary>The board header's label, and its hover text, on a date outside every sprint.</summary>
    public const string NoSprint = "No sprint covers this date";
    public const string NoSprintDescription = "Without a sprint there is no sprint leader, so nobody is picked as leader automatically. Sprints are set up from the Standups screen.";

    /// <summary>The board header's sprint label: the sprint's name with the working days left in it.</summary>
    public static string SprintCaption(SprintStatusDto sprint) => $"{sprint.Name} ({sprint.DaysLeft.ToDayCount()} left)";

    public static string SprintDescription(SprintStatusDto sprint, string? leaderName) =>
        $"{sprint.DaysLeft.ToDayCount()} left in {sprint.Name} ({Range(sprint.StartDate, sprint.EndDate)}), counting this date, weekdays only, less holidays."
        + (leaderName is null ? string.Empty : $" Led by {leaderName}.");

    /// <summary>The days off marker's hover text: whether the person is off on the board's date, and what their days off leave them in the rest of the sprint.</summary>
    public static string AvailabilityDescription(PersonAvailabilityDto availability, SprintStatusDto? sprint)
    {
        string? offOnDate = availability.IsOffOnDate ? $"Off on this date{(availability.OffNote is null ? string.Empty : $": {availability.OffNote}")}." : null;
        string? inSprint = sprint is not null && availability is { DaysOffInSprint: > 0, DaysLeftInSprint: { } daysLeft }
            ? $"{availability.DaysOffInSprint.Value.ToDayCount()} off in the rest of {sprint.Name}, leaving {daysLeft.ToDayCount()} of {sprint.DaysLeft.ToDayCount()} to contribute."
            : null;

        return string.Join(' ', new[] { offOnDate, inSprint }.OfType<string>());
    }
}
