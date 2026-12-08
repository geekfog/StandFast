using StandFast.Domain.Entities;
using StandFast.Domain.Enums;

namespace StandFast.Domain.Abstractions;

public interface IStandupRepository
{
    Task<IReadOnlyList<Standup>> GetAllAsync(CancellationToken cancellationToken = default);

    Task<Standup?> GetAsync(Guid id, CancellationToken cancellationToken = default);

    Task UpsertAsync(Standup standup, CancellationToken cancellationToken = default);

    Task DeleteAsync(Guid id, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<StandupMember>> GetMembersAsync(Guid standupId, RosterRole role, CancellationToken cancellationToken = default);

    /// <summary>Every membership in one role across every standup. Backs the People screen's column for that role, which cannot be answered from a single partition.</summary>
    Task<IReadOnlyList<StandupMember>> GetAllMembersAsync(RosterRole role, CancellationToken cancellationToken = default);

    Task UpsertMemberAsync(StandupMember member, CancellationToken cancellationToken = default);

    Task RemoveMemberAsync(Guid standupId, Guid personId, RosterRole role, CancellationToken cancellationToken = default);

    /// <summary>What has been recorded about one standup on one date, or null while nothing has been.</summary>
    Task<StandupMeeting?> GetMeetingAsync(Guid standupId, DateOnly meetingDate, CancellationToken cancellationToken = default);

    Task UpsertMeetingAsync(StandupMeeting meeting, CancellationToken cancellationToken = default);

    /// <summary>
    /// Every meeting row of one standup within the inclusive date range. Answers "what was recorded across this period" in one query, which is
    /// what the week strip's locked markers and the activity report both read.
    /// </summary>
    Task<IReadOnlyList<StandupMeeting>> GetMeetingsAsync(Guid standupId, DateOnly from, DateOnly to, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<Sprint>> GetSprintsAsync(Guid standupId, CancellationToken cancellationToken = default);

    /// <summary>Writes several of one standup's sprints in one transaction, all or none, up to the 100 the table service takes in one; a larger set is split.</summary>
    Task UpsertSprintsAsync(IReadOnlyCollection<Sprint> sprints, CancellationToken cancellationToken = default);

    Task DeleteSprintAsync(Guid standupId, Guid sprintId, CancellationToken cancellationToken = default);
}
