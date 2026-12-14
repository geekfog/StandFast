using FluentValidation;
using FluentValidation.Results;
using StandFast.Application.Auditing;
using StandFast.Application.Dtos;
using StandFast.Application.Mapping;
using StandFast.Application.Scheduling;
using StandFast.Application.Validation;
using StandFast.Domain.Abstractions;
using StandFast.Domain.Common;
using StandFast.Domain.Entities;

namespace StandFast.Application.Services;

public interface IHolidayService
{
    /// <summary>Every holiday, earliest first.</summary>
    Task<IReadOnlyList<HolidayDto>> GetAllAsync(CancellationToken cancellationToken = default);

    /// <summary>Refused when another holiday is already recorded on the same date.</summary>
    Task<Guid> SaveAsync(HolidayEditDto holiday, CancellationToken cancellationToken = default);

    Task DeleteAsync(Guid id, CancellationToken cancellationToken = default);
}

public interface ISprintService
{
    /// <summary>One standup's sprints, latest first.</summary>
    Task<IReadOnlyList<SprintDto>> GetForStandupAsync(Guid standupId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Refused when the dates overlap another of the standup's sprints. With <paramref name="moveLaterSprints"/> set on a stored sprint, every sprint
    /// after it moves by as many days as its end moved, and all of them are saved together.
    /// </summary>
    Task<Guid> SaveAsync(SprintEditDto sprint, bool moveLaterSprints = false, CancellationToken cancellationToken = default);

    /// <summary>Adds several of one standup's sprints together. Refused, with nothing saved, when any of them is invalid or overlaps another sprint, stored or new.</summary>
    Task<IReadOnlyList<Guid>> AddManyAsync(Guid standupId, IReadOnlyList<SprintEditDto> sprints, CancellationToken cancellationToken = default);

    /// <summary>
    /// Saves new dates for several of one standup's sprints together. Refused, with nothing saved, when any of them would end before it starts, overlap
    /// another sprint, or is no longer stored.
    /// </summary>
    Task SaveDatesAsync(Guid standupId, IReadOnlyList<SprintDatesDto> dates, CancellationToken cancellationToken = default);

    Task DeleteAsync(Guid standupId, Guid sprintId, CancellationToken cancellationToken = default);
}

public interface IDayOffService
{
    /// <summary>One person's days off, latest first.</summary>
    Task<IReadOnlyList<DayOffDto>> GetForPersonAsync(Guid personId, CancellationToken cancellationToken = default);

    Task<Guid> SaveAsync(DayOffEditDto dayOff, CancellationToken cancellationToken = default);

    Task DeleteAsync(Guid personId, Guid dayOffId, CancellationToken cancellationToken = default);
}

public sealed class HolidayService(IHolidayRepository holidays, IClock clock, IValidator<HolidayEditDto> validator, IAuditLog audit) : IHolidayService
{
    private const string AuditTargetType = nameof(Holiday);

    public async Task<IReadOnlyList<HolidayDto>> GetAllAsync(CancellationToken cancellationToken = default) =>
        [.. (await holidays.GetAllAsync(cancellationToken)).OrderBy(holiday => holiday.Date).Select(holiday => holiday.ToDto())];

    public async Task<Guid> SaveAsync(HolidayEditDto holiday, CancellationToken cancellationToken = default)
    {
        await validator.ValidateAndThrowAsync(holiday, cancellationToken);

        IReadOnlyList<Holiday> stored = await holidays.GetAllAsync(cancellationToken);
        if (stored.FirstOrDefault(other => other.Id != holiday.Id && other.Date == holiday.Date) is { } taken)
        {
            throw ValidationMessages.Failure(nameof(HolidayEditDto.Date), ValidationMessages.HolidayDateTaken(taken.Name));
        }

        Holiday? existing = stored.FirstOrDefault(other => other.Id == holiday.Id);
        Holiday entity = existing ?? new Holiday { CreatedUtc = clock.UtcNow };
        holiday.ApplyTo(entity);
        entity.ModifiedUtc = existing is null ? null : clock.UtcNow;

        await holidays.UpsertAsync(entity, cancellationToken);
        audit.Record(existing is null ? AuditEvents.HolidayCreated : AuditEvents.HolidayUpdated, AuditTargetType, entity.Id.ToString(), $"{entity.Name} on {MeetingCalendar.ToRouteValue(entity.Date)}");

        return entity.Id;
    }

    public async Task DeleteAsync(Guid id, CancellationToken cancellationToken = default)
    {
        if (await holidays.GetAsync(id, cancellationToken) is not { } existing)
        {
            return;
        }

        await holidays.DeleteAsync(id, cancellationToken);
        audit.Record(AuditEvents.HolidayDeleted, AuditTargetType, id.ToString(), $"{existing.Name} on {MeetingCalendar.ToRouteValue(existing.Date)}");
    }
}

public sealed class SprintService(IStandupRepository standups, IPersonRepository people, IClock clock, IValidator<SprintEditDto> validator, IAuditLog audit) : ISprintService
{
    private const string AuditTargetType = nameof(Sprint);

    public async Task<IReadOnlyList<SprintDto>> GetForStandupAsync(Guid standupId, CancellationToken cancellationToken = default) =>
        [.. (await standups.GetSprintsAsync(standupId, cancellationToken)).OrderByDescending(sprint => sprint.StartDate).Select(sprint => sprint.ToDto())];

    public async Task<Guid> SaveAsync(SprintEditDto sprint, bool moveLaterSprints = false, CancellationToken cancellationToken = default)
    {
        await validator.ValidateAndThrowAsync(sprint, cancellationToken);

        IReadOnlyList<Sprint> stored = await standups.GetSprintsAsync(sprint.StandupId, cancellationToken);
        IReadOnlyList<SprintDto> before = [.. stored.Select(other => other.ToDto())];
        Sprint? existing = stored.FirstOrDefault(other => other.Id == sprint.Id);
        Sprint entity = existing ?? new Sprint { CreatedUtc = clock.UtcNow };

        // A leader kept from before may have left the rosters since, which does not stop the rest of the sprint from being edited.
        if (sprint.LeaderPersonId != existing?.LeaderPersonId)
        {
            await GuardLeadersAsync(sprint.StandupId, [sprint], (_, message) => message, cancellationToken);
        }

        IReadOnlyList<SprintDto> after = existing is not null && moveLaterSprints
            ? SprintSchedule.Move(before, existing.Id, sprint.ToDateRange())
            : [.. before.Where(other => other.Id != entity.Id), sprint.ToDto(entity.Id)];
        IReadOnlyList<SprintDto> movedLater = [.. SprintSchedule.Changed(before, after).Where(other => other.Id != entity.Id)];

        if (SprintSchedule.FirstOverlap(after, new HashSet<Guid>([entity.Id, .. movedLater.Select(other => other.Id)])) is { } overlap)
        {
            throw ValidationMessages.Failure(nameof(SprintEditDto.StartDate), overlap.Changed.Id == entity.Id
                ? ValidationMessages.SprintOverlap(overlap.Other.Name)
                : ValidationMessages.SprintsOverlap(overlap.Changed.Name, overlap.Other.Name));
        }

        sprint.ApplyTo(entity);
        entity.ModifiedUtc = existing is null ? null : clock.UtcNow;

        await SaveTogetherAsync([(entity, existing is null ? AuditEvents.SprintCreated : AuditEvents.SprintUpdated), .. WithDates(stored, movedLater)], cancellationToken);

        return entity.Id;
    }

    public async Task<IReadOnlyList<Guid>> AddManyAsync(Guid standupId, IReadOnlyList<SprintEditDto> sprints, CancellationToken cancellationToken = default)
    {
        if (sprints.Count == 0)
        {
            throw ValidationMessages.Failure(nameof(SprintEditDto.Name), ValidationMessages.SprintsToAddRequired);
        }

        foreach (SprintEditDto sprint in sprints)
        {
            sprint.StandupId = standupId;
        }

        List<ValidationFailure> failures = [];
        foreach (SprintEditDto sprint in sprints)
        {
            failures.AddRange((await validator.ValidateAsync(sprint, cancellationToken)).Errors.Select(failure => new ValidationFailure(failure.PropertyName, ValidationMessages.ForSprint(sprint.Name, failure.ErrorMessage))));
        }

        if (failures.Count > 0)
        {
            throw new ValidationException(failures);
        }

        await GuardLeadersAsync(standupId, sprints, (sprint, message) => ValidationMessages.ForSprint(sprint.Name, message), cancellationToken);

        IReadOnlyList<Sprint> stored = await standups.GetSprintsAsync(standupId, cancellationToken);
        List<Sprint> added = [.. sprints.Select(sprint =>
        {
            Sprint entity = new() { CreatedUtc = clock.UtcNow };
            sprint.ApplyTo(entity);
            return entity;
        })];

        IReadOnlyList<SprintDto> after = [.. stored.Concat(added).Select(sprint => sprint.ToDto())];
        if (SprintSchedule.FirstOverlap(after, new HashSet<Guid>(added.Select(sprint => sprint.Id))) is { } overlap)
        {
            throw ValidationMessages.Failure(nameof(SprintEditDto.StartDate), ValidationMessages.SprintsOverlap(overlap.Changed.Name, overlap.Other.Name));
        }

        await SaveTogetherAsync([.. added.Select(sprint => (sprint, AuditEvents.SprintCreated))], cancellationToken);

        return [.. added.Select(sprint => sprint.Id)];
    }

    public async Task SaveDatesAsync(Guid standupId, IReadOnlyList<SprintDatesDto> dates, CancellationToken cancellationToken = default)
    {
        IReadOnlyList<Sprint> stored = await standups.GetSprintsAsync(standupId, cancellationToken);
        IReadOnlyList<SprintDto> before = [.. stored.Select(sprint => sprint.ToDto())];
        Dictionary<Guid, SprintDatesDto> datesById = dates.ToDictionary(change => change.Id);

        if (datesById.Keys.Any(id => before.All(sprint => sprint.Id != id)))
        {
            throw ValidationMessages.Failure(nameof(SprintDatesDto.Id), ValidationMessages.SprintNotFound);
        }

        IReadOnlyList<SprintDto> after = [.. before.Select(sprint => datesById.TryGetValue(sprint.Id, out SprintDatesDto? change)
            ? sprint with { StartDate = change.StartDate, EndDate = change.EndDate }
            : sprint)];
        IReadOnlyList<SprintDto> changed = SprintSchedule.Changed(before, after);

        if (changed.FirstOrDefault(sprint => !sprint.Dates.IsValid) is { } backwards)
        {
            throw ValidationMessages.Failure(nameof(SprintDatesDto.EndDate), ValidationMessages.SprintEndsBeforeStart(backwards.Name));
        }

        if (SprintSchedule.FirstOverlap(after, new HashSet<Guid>(changed.Select(sprint => sprint.Id))) is { } overlap)
        {
            throw ValidationMessages.Failure(nameof(SprintDatesDto.StartDate), ValidationMessages.SprintsOverlap(overlap.Changed.Name, overlap.Other.Name));
        }

        await SaveTogetherAsync([.. WithDates(stored, changed)], cancellationToken);
    }

    public async Task DeleteAsync(Guid standupId, Guid sprintId, CancellationToken cancellationToken = default)
    {
        if ((await standups.GetSprintsAsync(standupId, cancellationToken)).FirstOrDefault(sprint => sprint.Id == sprintId) is not { } existing)
        {
            return;
        }

        await standups.DeleteSprintAsync(standupId, sprintId, cancellationToken);
        audit.Record(AuditEvents.SprintDeleted, AuditTargetType, sprintId.ToString(), existing.Name);
    }

    /// <summary>Refuses a leader who is not active on any of the standup's rosters, with the message <paramref name="describe"/> gives for the sprint naming them.</summary>
    private async Task GuardLeadersAsync(Guid standupId, IEnumerable<SprintEditDto> sprints, Func<SprintEditDto, string, string> describe, CancellationToken cancellationToken)
    {
        List<SprintEditDto> led = [.. sprints.Where(sprint => sprint.LeaderPersonId is not null)];
        if (led.Count == 0)
        {
            return;
        }

        HashSet<Guid> members = [.. (await standups.GetActiveMembersAsync(people, standupId, cancellationToken)).Select(member => member.PersonId)];
        List<ValidationFailure> failures = [.. led
            .Where(sprint => !members.Contains(sprint.LeaderPersonId!.Value))
            .Select(sprint => new ValidationFailure(nameof(SprintEditDto.LeaderPersonId), describe(sprint, ValidationMessages.SprintLeaderNotMember)))];

        if (failures.Count > 0)
        {
            throw new ValidationException(failures);
        }
    }

    /// <summary>The stored sprints matching <paramref name="moved"/>, given the moved dates, each to be recorded as updated.</summary>
    private IEnumerable<(Sprint Sprint, string AuditEvent)> WithDates(IReadOnlyList<Sprint> stored, IEnumerable<SprintDto> moved)
    {
        foreach (SprintDto change in moved)
        {
            Sprint sprint = stored.Single(other => other.Id == change.Id);
            sprint.StartDate = change.StartDate;
            sprint.EndDate = change.EndDate;
            sprint.ModifiedUtc = clock.UtcNow;

            yield return (sprint, AuditEvents.SprintUpdated);
        }
    }

    private async Task SaveTogetherAsync(IReadOnlyList<(Sprint Sprint, string AuditEvent)> writes, CancellationToken cancellationToken)
    {
        if (writes.Count == 0)
        {
            return;
        }

        await standups.UpsertSprintsAsync([.. writes.Select(write => write.Sprint)], cancellationToken);

        foreach ((Sprint sprint, string auditEvent) in writes)
        {
            audit.Record(auditEvent, AuditTargetType, sprint.Id.ToString(), $"{sprint.Name}: {MeetingCalendar.ToRouteValue(sprint.StartDate)} to {MeetingCalendar.ToRouteValue(sprint.EndDate)}");
        }
    }
}

public sealed class DayOffService(IPersonRepository people, IClock clock, IValidator<DayOffEditDto> validator, IAuditLog audit) : IDayOffService
{
    private const string AuditTargetType = nameof(PersonDayOff);

    public async Task<IReadOnlyList<DayOffDto>> GetForPersonAsync(Guid personId, CancellationToken cancellationToken = default) =>
        [.. (await people.GetDaysOffAsync(personId, cancellationToken)).OrderByDescending(dayOff => dayOff.StartDate).Select(dayOff => dayOff.ToDto())];

    public async Task<Guid> SaveAsync(DayOffEditDto dayOff, CancellationToken cancellationToken = default)
    {
        await validator.ValidateAndThrowAsync(dayOff, cancellationToken);

        PersonDayOff? existing = (await people.GetDaysOffAsync(dayOff.PersonId, cancellationToken)).FirstOrDefault(other => other.Id == dayOff.Id);
        PersonDayOff entity = existing ?? new PersonDayOff { CreatedUtc = clock.UtcNow };
        dayOff.ApplyTo(entity);
        entity.ModifiedUtc = existing is null ? null : clock.UtcNow;

        await people.UpsertDayOffAsync(entity, cancellationToken);
        audit.Record(existing is null ? AuditEvents.DayOffCreated : AuditEvents.DayOffUpdated, AuditTargetType, entity.Id.ToString(), Describe(entity));

        return entity.Id;
    }

    public async Task DeleteAsync(Guid personId, Guid dayOffId, CancellationToken cancellationToken = default)
    {
        if ((await people.GetDaysOffAsync(personId, cancellationToken)).FirstOrDefault(dayOff => dayOff.Id == dayOffId) is not { } existing)
        {
            return;
        }

        await people.DeleteDayOffAsync(personId, dayOffId, cancellationToken);
        audit.Record(AuditEvents.DayOffDeleted, AuditTargetType, dayOffId.ToString(), Describe(existing));
    }

    private static string Describe(PersonDayOff dayOff) =>
        $"{dayOff.PersonId}: {MeetingCalendar.ToRouteValue(dayOff.StartDate)} to {MeetingCalendar.ToRouteValue(dayOff.EndDate)}";
}
