using StandFast.Application.Dtos;
using StandFast.Application.Scheduling;
using StandFast.Domain.Common;

namespace StandFast.Application.Tests.Scheduling;

/// <summary>How a sprint's move carries the sprints after it, keeping the gaps between them.</summary>
public sealed class SprintScheduleTests
{
    private static readonly DateOnly Monday = new(2026, 9, 14);
    private static readonly Guid StandupId = Guid.CreateVersion7();

    /// <summary>Three two-week sprints, Monday to the second Friday, with a weekend between each.</summary>
    private static readonly IReadOnlyList<SprintDto> Schedule = [Sprint("Sprint 28", 0), Sprint("Sprint 29", 14), Sprint("Sprint 30", 28)];

    [Fact]
    public void ExtendingASprint_MovesEveryLaterSprintByTheSameDays_AndLeavesEarlierOnesAlone()
    {
        IReadOnlyList<SprintDto> after = SprintSchedule.Stretch(Schedule, Schedule[1].Id, 3);

        Assert.Equal(Schedule[0], after[0]);
        Assert.Equal(new DateRange(Monday.AddDays(14), Monday.AddDays(28)), after[1].Dates);
        Assert.Equal(new DateRange(Monday.AddDays(31), Monday.AddDays(42)), after[2].Dates);
    }

    [Fact]
    public void ShiftingASprint_MovesItAndEveryLaterSprint_WithoutChangingTheirLengths()
    {
        IReadOnlyList<SprintDto> after = SprintSchedule.Shift(Schedule, Schedule[1].Id, 7);

        Assert.Equal(Schedule[0], after[0]);
        Assert.Equal(new DateRange(Monday.AddDays(21), Monday.AddDays(32)), after[1].Dates);
        Assert.Equal(new DateRange(Monday.AddDays(35), Monday.AddDays(46)), after[2].Dates);
        Assert.Equal([after[1].Id, after[2].Id], SprintSchedule.Changed(Schedule, after).Select(sprint => sprint.Id));
    }

    [Fact]
    public void ShiftingASprintIntoTheOneBeforeIt_IsReportedAsAnOverlap()
    {
        IReadOnlyList<SprintDto> after = SprintSchedule.Shift(Schedule, Schedule[1].Id, -3);
        HashSet<Guid> changed = [.. SprintSchedule.Changed(Schedule, after).Select(sprint => sprint.Id)];

        SprintOverlap? overlap = SprintSchedule.FirstOverlap(after, changed);

        Assert.Equal(("Sprint 29", "Sprint 28"), (overlap?.Changed.Name, overlap?.Other.Name));
    }

    [Fact]
    public void AnOverlapAmongUnchangedSprints_IsNotReported()
    {
        IReadOnlyList<SprintDto> overlapping = [Sprint("Sprint 28", 0), Sprint("Sprint 28b", 7), Sprint("Sprint 30", 28)];
        IReadOnlyList<SprintDto> after = SprintSchedule.Stretch(overlapping, overlapping[2].Id, 1);

        Assert.Null(SprintSchedule.FirstOverlap(after, new HashSet<Guid>([overlapping[2].Id])));
    }

    private static SprintDto Sprint(string name, int startOffset) => new(Guid.CreateVersion7(), StandupId, name, Monday.AddDays(startOffset), Monday.AddDays(startOffset + 11), null, null);
}
