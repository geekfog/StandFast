using StandFast.Application.Dtos;
using StandFast.Application.Mapping;
using StandFast.Domain.Abstractions;
using StandFast.Domain.Entities;
using StandFast.Domain.Enums;

namespace StandFast.Application.Services;

/// <summary>Who belongs to a standup across all its rosters, which is who can be named a sprint's leader.</summary>
public static class StandupRosters
{
    /// <summary>Everyone active on any of the standup's rosters whose person record is active, once each, by display name.</summary>
    public static async Task<IReadOnlyList<StandupMemberDto>> GetActiveMembersAsync(this IStandupRepository standups, IPersonRepository people, Guid standupId, CancellationToken cancellationToken = default)
    {
        Task<IReadOnlyList<StandupMember>>[] rosterTasks = [.. RosterRoleExtensions.InDisplayOrder.Select(role => standups.GetMembersAsync(standupId, role, cancellationToken))];
        Task<IReadOnlyList<Person>> peopleTask = people.GetAllAsync(cancellationToken);
        await Task.WhenAll([.. rosterTasks, peopleTask]);

        Dictionary<Guid, Person> activePeople = peopleTask.Result.Where(person => person.IsActive).ToDictionary(person => person.Id);

        return [.. rosterTasks
            .SelectMany(task => task.Result)
            .Where(member => member.IsActive)
            .DistinctBy(member => member.PersonId)
            .ToRoster(activePeople)
            .OrderBy(member => member.DisplayName, StringComparer.OrdinalIgnoreCase)];
    }
}
