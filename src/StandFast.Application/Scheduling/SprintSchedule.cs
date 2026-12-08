using StandFast.Application.Dtos;
using StandFast.Domain.Common;

namespace StandFast.Application.Scheduling;

/// <summary>
/// How one standup's sprints move together. When a sprint's end moves, every sprint after it moves by the same number of days, so the gaps between
/// them are kept. Used by the sprint form, the schedule view, and the service that saves what either produces.
/// </summary>
public static class SprintSchedule
{
    /// <summary>The sprints that start after <paramref name="sprintId"/> ends, which are the ones that move with it.</summary>
    public static IEnumerable<SprintDto> Later(IEnumerable<SprintDto> schedule, Guid sprintId)
    {
        List<SprintDto> sprints = [.. schedule];
        DateOnly end = sprints.Single(sprint => sprint.Id == sprintId).EndDate;

        return sprints.Where(sprint => sprint.StartDate > end);
    }

    /// <summary>The schedule after <paramref name="sprintId"/> takes <paramref name="dates"/>, with every later sprint moved by as many days as its end moved.</summary>
    public static IReadOnlyList<SprintDto> Move(IEnumerable<SprintDto> schedule, Guid sprintId, DateRange dates)
    {
        List<SprintDto> sprints = [.. schedule];
        SprintDto moving = sprints.Single(sprint => sprint.Id == sprintId);
        HashSet<Guid> later = [.. Later(sprints, sprintId).Select(sprint => sprint.Id)];
        int days = dates.End.DayNumber - moving.EndDate.DayNumber;

        return [.. sprints.Select(sprint =>
            sprint.Id == sprintId ? sprint with { StartDate = dates.Start, EndDate = dates.End }
            : later.Contains(sprint.Id) ? MovedBy(sprint, days)
            : sprint)];
    }

    /// <summary>The schedule after <paramref name="sprintId"/> moves <paramref name="days"/> days, later when positive, taking every later sprint with it.</summary>
    public static IReadOnlyList<SprintDto> Shift(IEnumerable<SprintDto> schedule, Guid sprintId, int days)
    {
        List<SprintDto> sprints = [.. schedule];
        DateRange dates = sprints.Single(sprint => sprint.Id == sprintId).Dates;

        return Move(sprints, sprintId, new DateRange(dates.Start.AddDays(days), dates.End.AddDays(days)));
    }

    /// <summary>The schedule after <paramref name="sprintId"/> ends <paramref name="days"/> days later, or earlier when negative, taking every later sprint with it.</summary>
    public static IReadOnlyList<SprintDto> Stretch(IEnumerable<SprintDto> schedule, Guid sprintId, int days)
    {
        List<SprintDto> sprints = [.. schedule];
        DateRange dates = sprints.Single(sprint => sprint.Id == sprintId).Dates;

        return Move(sprints, sprintId, dates with { End = dates.End.AddDays(days) });
    }

    /// <summary>The sprints in <paramref name="after"/> whose dates differ from the same sprint in <paramref name="before"/>. A sprint missing from either is left out.</summary>
    public static IReadOnlyList<SprintDto> Changed(IEnumerable<SprintDto> before, IEnumerable<SprintDto> after)
    {
        Dictionary<Guid, DateRange> original = before.ToDictionary(sprint => sprint.Id, sprint => sprint.Dates);

        return [.. after.Where(sprint => original.TryGetValue(sprint.Id, out DateRange dates) && dates != sprint.Dates)];
    }

    /// <summary>
    /// The first sprint among <paramref name="changedIds"/> whose dates overlap another sprint, with that other sprint, or null when none do. Only changed
    /// sprints are checked, so an overlap already stored elsewhere in the schedule never blocks an unrelated change.
    /// </summary>
    public static SprintOverlap? FirstOverlap(IEnumerable<SprintDto> schedule, IReadOnlySet<Guid> changedIds)
    {
        List<SprintDto> sprints = [.. schedule.OrderBy(sprint => sprint.StartDate)];

        return sprints
            .Where(sprint => changedIds.Contains(sprint.Id))
            .SelectMany(changed => sprints.Where(other => other.Id != changed.Id && other.Dates.Overlaps(changed.Dates)).Select(other => new SprintOverlap(changed, other)))
            .FirstOrDefault();
    }

    private static SprintDto MovedBy(SprintDto sprint, int days) => sprint with { StartDate = sprint.StartDate.AddDays(days), EndDate = sprint.EndDate.AddDays(days) };
}

/// <summary>Two sprints whose dates overlap: <paramref name="Changed"/>, which was being moved, and <paramref name="Other"/>, which it ran into.</summary>
public sealed record SprintOverlap(SprintDto Changed, SprintDto Other);
