namespace StandFast.Domain.Common;

/// <summary>Who leads a date after someone's attendance changes, so the board service and the board's own copy of the date agree without a refetch.</summary>
public static class MeetingLeader
{
    /// <summary>
    /// The date's leader after <paramref name="personId"/> goes from <paramref name="wasAttending"/> to <paramref name="attending"/>. Only someone attending can lead,
    /// so a leader who stops attending stops leading, and the sprint's leader takes the lead on being marked as here while nobody leads the date yet.
    /// </summary>
    public static Guid? AfterAttendanceChange(Guid? leaderPersonId, Guid personId, bool wasAttending, bool attending, Guid? sprintLeaderPersonId) =>
        !attending && leaderPersonId == personId ? null
        : attending && !wasAttending && leaderPersonId is null && personId == sprintLeaderPersonId ? personId
        : leaderPersonId;
}
