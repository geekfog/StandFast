using FluentValidation;
using StandFast.Application.Dtos;
using StandFast.Application.Services;
using StandFast.Application.Tests.Fakes;
using StandFast.Application.Validation;
using StandFast.Domain.Entities;
using StandFast.Domain.Enums;

namespace StandFast.Application.Tests.Services;

/// <summary>The rules for saving holidays, sprints, and days off that only what is already stored can check.</summary>
public sealed class CalendarServiceTests
{
    private static readonly DateOnly Monday = new(2026, 9, 14);

    private readonly InMemoryHolidayRepository holidays = new();
    private readonly InMemoryStandupRepository standups = new();
    private readonly InMemoryPersonRepository people = new();
    private readonly FixedClock clock = new(BoardTestContext.Now);

    [Fact]
    public async Task SavingASecondHolidayOnTheSameDate_IsRefused_ButEditingTheFirstIsNot()
    {
        HolidayService service = new(holidays, clock, new HolidayEditDtoValidator(), new RecordingAuditLog());
        Guid first = await service.SaveAsync(new HolidayEditDto { Date = Monday, Name = "Founders Day" });

        ValidationException refused = await Assert.ThrowsAsync<ValidationException>(() => service.SaveAsync(new HolidayEditDto { Date = Monday, Name = "Other" }));
        await service.SaveAsync(new HolidayEditDto { Id = first, Date = Monday, Name = "Founders' Day" });

        Assert.Contains(refused.Errors, error => error.ErrorMessage == ValidationMessages.HolidayDateTaken("Founders Day"));
        Assert.Equal("Founders' Day", (await service.GetAllAsync()).Single().Name);
    }

    [Fact]
    public async Task SavingASprintThatOverlapsAnother_IsRefused_ButOneThatFollowsItIsNot()
    {
        Guid standupId = Guid.CreateVersion7();
        SprintService service = NewSprintService();
        await service.SaveAsync(new SprintEditDto { StandupId = standupId, Name = "Sprint 28", StartDate = Monday, EndDate = Monday.AddDays(11) });

        ValidationException refused = await Assert.ThrowsAsync<ValidationException>(
            () => service.SaveAsync(new SprintEditDto { StandupId = standupId, Name = "Sprint 29", StartDate = Monday.AddDays(11), EndDate = Monday.AddDays(25) }));
        await service.SaveAsync(new SprintEditDto { StandupId = standupId, Name = "Sprint 29", StartDate = Monday.AddDays(14), EndDate = Monday.AddDays(25) });

        Assert.Contains(refused.Errors, error => error.ErrorMessage == ValidationMessages.SprintOverlap("Sprint 28"));
        Assert.Equal(["Sprint 29", "Sprint 28"], (await service.GetForStandupAsync(standupId)).Select(sprint => sprint.Name));
    }

    [Fact]
    public async Task ExtendingASprintWithLaterSprintsMoved_MovesThemByTheSameDays_AndWithoutItIsRefusedForTheOverlap()
    {
        Guid standupId = Guid.CreateVersion7();
        SprintService service = NewSprintService();
        Guid first = await service.SaveAsync(new SprintEditDto { StandupId = standupId, Name = "Sprint 28", StartDate = Monday, EndDate = Monday.AddDays(11) });
        await service.SaveAsync(new SprintEditDto { StandupId = standupId, Name = "Sprint 29", StartDate = Monday.AddDays(14), EndDate = Monday.AddDays(25) });
        SprintEditDto extended = new() { Id = first, StandupId = standupId, Name = "Sprint 28", StartDate = Monday, EndDate = Monday.AddDays(14) };

        ValidationException refused = await Assert.ThrowsAsync<ValidationException>(() => service.SaveAsync(extended));
        await service.SaveAsync(extended, moveLaterSprints: true);

        Assert.Contains(refused.Errors, error => error.ErrorMessage == ValidationMessages.SprintOverlap("Sprint 29"));
        SprintDto moved = (await service.GetForStandupAsync(standupId)).First();
        Assert.Equal((Monday.AddDays(17), Monday.AddDays(28)), (moved.StartDate, moved.EndDate));
    }

    [Fact]
    public async Task SavingScheduleDates_SavesEveryChange_OrNoneWhenOneWouldOverlap()
    {
        Guid standupId = Guid.CreateVersion7();
        SprintService service = NewSprintService();
        Guid first = await service.SaveAsync(new SprintEditDto { StandupId = standupId, Name = "Sprint 28", StartDate = Monday, EndDate = Monday.AddDays(11) });
        Guid second = await service.SaveAsync(new SprintEditDto { StandupId = standupId, Name = "Sprint 29", StartDate = Monday.AddDays(14), EndDate = Monday.AddDays(25) });

        ValidationException refused = await Assert.ThrowsAsync<ValidationException>(
            () => service.SaveDatesAsync(standupId, [new SprintDatesDto(second, Monday.AddDays(7), Monday.AddDays(18))]));
        await service.SaveDatesAsync(standupId, [new SprintDatesDto(first, Monday, Monday.AddDays(13)), new SprintDatesDto(second, Monday.AddDays(16), Monday.AddDays(27))]);

        Assert.Contains(refused.Errors, error => error.ErrorMessage == ValidationMessages.SprintsOverlap("Sprint 29", "Sprint 28"));
        Assert.Equal([Monday.AddDays(16), Monday], (await service.GetForStandupAsync(standupId)).Select(sprint => sprint.StartDate));
    }

    [Fact]
    public async Task SavingScheduleDatesForARemovedSprint_IsRefused()
    {
        SprintService service = NewSprintService();

        ValidationException refused = await Assert.ThrowsAsync<ValidationException>(
            () => service.SaveDatesAsync(Guid.CreateVersion7(), [new SprintDatesDto(Guid.CreateVersion7(), Monday, Monday)]));

        Assert.Contains(refused.Errors, error => error.ErrorMessage == ValidationMessages.SprintNotFound);
    }

    [Fact]
    public async Task AddingManySprints_SavesThemAll_OrNoneWhenOneOverlapsAStoredOrNewSprint()
    {
        Guid standupId = Guid.CreateVersion7();
        SprintService service = NewSprintService();
        await service.SaveAsync(new SprintEditDto { StandupId = standupId, Name = "Sprint 28", StartDate = Monday, EndDate = Monday.AddDays(11) });

        ValidationException overlapsStored = await Assert.ThrowsAsync<ValidationException>(() => service.AddManyAsync(standupId,
        [
            new SprintEditDto { Name = "Sprint 29", StartDate = Monday.AddDays(14), EndDate = Monday.AddDays(25) },
            new SprintEditDto { Name = "Sprint 28b", StartDate = Monday.AddDays(7), EndDate = Monday.AddDays(9) },
        ]));
        ValidationException overlapsNew = await Assert.ThrowsAsync<ValidationException>(() => service.AddManyAsync(standupId,
        [
            new SprintEditDto { Name = "Sprint 29", StartDate = Monday.AddDays(14), EndDate = Monday.AddDays(25) },
            new SprintEditDto { Name = "Sprint 30", StartDate = Monday.AddDays(25), EndDate = Monday.AddDays(39) },
        ]));
        IReadOnlyList<Guid> added = await service.AddManyAsync(standupId,
        [
            new SprintEditDto { Name = "Sprint 29", StartDate = Monday.AddDays(14), EndDate = Monday.AddDays(25), Note = "**Freeze** Thursday" },
            new SprintEditDto { Name = "Sprint 30", StartDate = Monday.AddDays(28), EndDate = Monday.AddDays(39) },
        ]);

        Assert.Contains(overlapsStored.Errors, error => error.ErrorMessage == ValidationMessages.SprintsOverlap("Sprint 28b", "Sprint 28"));
        Assert.Contains(overlapsNew.Errors, error => error.ErrorMessage == ValidationMessages.SprintsOverlap("Sprint 29", "Sprint 30"));
        Assert.Equal(2, added.Count);
        Assert.Equal(["Sprint 30", "Sprint 29", "Sprint 28"], (await service.GetForStandupAsync(standupId)).Select(sprint => sprint.Name));
    }

    [Fact]
    public async Task AddingManySprints_NamesTheSprintEachProblemBelongsTo()
    {
        SprintService service = NewSprintService();

        ValidationException refused = await Assert.ThrowsAsync<ValidationException>(() => service.AddManyAsync(Guid.CreateVersion7(),
            [new SprintEditDto { Name = "Sprint 29", StartDate = Monday.AddDays(5), EndDate = Monday }]));

        Assert.Contains(refused.Errors, error => error.ErrorMessage == ValidationMessages.ForSprint("Sprint 29", ValidationMessages.EndBeforeStart));
    }

    [Fact]
    public async Task SavingASprintLeader_AcceptsAnyoneActiveOnTheStandupsRosters_AndRefusesAnyoneElse()
    {
        Standup standup = new() { Name = "Platform daily" };
        await standups.UpsertAsync(standup);
        Person guest = new() { FirstName = "Ada", LastName = "Lovelace", Email = "ada@example.com" };
        Person outsider = new() { FirstName = "Ben", LastName = "Babbage", Email = "ben@example.com" };
        await people.UpsertAsync(guest);
        await people.UpsertAsync(outsider);
        await standups.UpsertMemberAsync(new StandupMember { StandupId = standup.Id, PersonId = guest.Id, Role = RosterRole.Guest, IsActive = true });
        SprintService service = NewSprintService();

        ValidationException refused = await Assert.ThrowsAsync<ValidationException>(() => service.SaveAsync(
            new SprintEditDto { StandupId = standup.Id, Name = "Sprint 28", StartDate = Monday, EndDate = Monday.AddDays(11), LeaderPersonId = outsider.Id }));
        await service.SaveAsync(new SprintEditDto { StandupId = standup.Id, Name = "Sprint 28", StartDate = Monday, EndDate = Monday.AddDays(11), LeaderPersonId = guest.Id });

        Assert.Contains(refused.Errors, error => error.ErrorMessage == ValidationMessages.SprintLeaderNotMember);
        Assert.Equal(guest.Id, (await service.GetForStandupAsync(standup.Id)).Single().LeaderPersonId);
    }

    [Fact]
    public async Task SavingDaysOffThatEndBeforeTheyStart_IsRefused()
    {
        DayOffService service = new(people, clock, new DayOffEditDtoValidator(), new RecordingAuditLog());

        ValidationException refused = await Assert.ThrowsAsync<ValidationException>(
            () => service.SaveAsync(new DayOffEditDto { PersonId = Guid.CreateVersion7(), StartDate = Monday, EndDate = Monday.AddDays(-1) }));

        Assert.Contains(refused.Errors, error => error.ErrorMessage == ValidationMessages.EndBeforeStart);
    }

    [Fact]
    public async Task RemovingAPerson_RemovesTheirDaysOff()
    {
        Person ada = new() { FirstName = "Ada", LastName = "Lovelace", Email = "ada@example.com" };
        await people.UpsertAsync(ada);
        DayOffService service = new(people, clock, new DayOffEditDtoValidator(), new RecordingAuditLog());
        await service.SaveAsync(new DayOffEditDto { PersonId = ada.Id, StartDate = Monday, EndDate = Monday, Note = "  " });

        Assert.Null((await service.GetForPersonAsync(ada.Id)).Single().Note);

        await new PersonService(people, new InMemoryTaskRepository(), clock, new PersonEditDtoValidator(), new RecordingAuditLog()).DeleteAsync(ada.Id);

        Assert.Empty(await service.GetForPersonAsync(ada.Id));
    }

    private SprintService NewSprintService() => new(standups, people, clock, new SprintEditDtoValidator(), new RecordingAuditLog());
}
