using StandFast.Application.Dtos;
using StandFast.Application.Tests.Fakes;
using StandFast.Domain.Entities;
using StandFast.Domain.Enums;

namespace StandFast.Application.Tests.Services;

public sealed class BoardServiceTests
{
    /// <summary>Gives the standup a sprint covering <see cref="BoardTestContext.Today"/>, led by <paramref name="leader"/>.</summary>
    private static Task AddSprintLedByAsync(BoardTestContext context, Person leader) => context.Standups.UpsertSprintsAsync(
        [new Sprint { StandupId = context.Standup.Id, Name = "Sprint 29", StartDate = BoardTestContext.Yesterday, EndDate = BoardTestContext.Today.AddDays(10), LeaderPersonId = leader.Id }]);

    [Fact]
    public async Task GetBoardAsync_PutsEveryRosterMemberInTheRosterColumn()
    {
        BoardTestContext context = new();
        await context.AddMemberAsync("Ada", "Lovelace");
        await context.AddMemberAsync("Grace", "Hopper");

        StandupBoardDto board = await context.Service.GetBoardAsync(context.Standup.Id, BoardTestContext.Today);

        Assert.Equal(2, board.Participants.Count);
        Assert.All(board.Participants, participant => Assert.Equal(AttendanceState.Roster, participant.State));
    }

    [Theory]
    [InlineData(1, AttendanceState.Available)]
    [InlineData(2, AttendanceState.Presented)]
    [InlineData(3, AttendanceState.Presented)]
    public async Task AdvanceAsync_MovesThroughTheColumnsAndStopsAtPresented(int taps, AttendanceState expected)
    {
        BoardTestContext context = new();
        Person person = await context.AddMemberAsync("Ada", "Lovelace");

        BoardParticipantDto? participant = null;
        for (int tap = 0; tap < taps; tap++)
        {
            participant = await context.Service.AdvanceAsync(context.Standup.Id, BoardTestContext.Today, person.Id);
        }

        Assert.Equal(expected, participant!.State);
        Assert.Equal(BoardTestContext.Now, participant.MarkedAvailableUtc);
    }

    [Fact]
    public async Task RevertAsync_UndoesTheLastTapAndClearsThePresentedTimestamp()
    {
        BoardTestContext context = new();
        Person person = await context.AddMemberAsync("Ada", "Lovelace");

        await context.Service.AdvanceAsync(context.Standup.Id, BoardTestContext.Today, person.Id);
        await context.Service.AdvanceAsync(context.Standup.Id, BoardTestContext.Today, person.Id);
        BoardParticipantDto? participant = await context.Service.RevertAsync(context.Standup.Id, BoardTestContext.Today, person.Id);

        Assert.Equal(AttendanceState.Available, participant!.State);
        Assert.Null(participant.PresentedUtc);
    }

    [Fact]
    public async Task GetBoardAsync_SurfacesTheMostRecentEarlierEntryAsThePriorUpdate()
    {
        BoardTestContext context = new();
        Person person = await context.AddMemberAsync("Ada", "Lovelace");

        await context.Entries.UpsertAsync(new StandupEntry
        {
            StandupId = context.Standup.Id,
            PersonId = person.Id,
            MeetingDate = BoardTestContext.Yesterday,
            Update = "Shipped the analytics endpoint.",
            UpdateSavedUtc = BoardTestContext.Now.AddDays(-1),
        });

        StandupBoardDto board = await context.Service.GetBoardAsync(context.Standup.Id, BoardTestContext.Today);
        BoardParticipantDto participant = Assert.Single(board.Participants);

        Assert.Equal("Shipped the analytics endpoint.", participant.PriorUpdate);
        Assert.Equal(BoardTestContext.Yesterday, participant.PriorMeetingDate);
        Assert.True(participant.HasPrior);
        Assert.Null(participant.Update);
    }

    [Fact]
    public async Task SaveUpdateAsync_StoresTheMarkdownAndStampsTheSaveTime()
    {
        BoardTestContext context = new();
        Person person = await context.AddMemberAsync("Ada", "Lovelace");

        BoardParticipantDto? participant = await context.Service.SaveUpdateAsync(new ParticipantUpdateDto
        {
            StandupId = context.Standup.Id,
            PersonId = person.Id,
            MeetingDate = BoardTestContext.Today,
            Update = "  **Done** the migration.  ",
            Blockers = "   ",
            ParkingLot = "  Talk about the _schema_  ",
        });

        Assert.Equal("**Done** the migration.", participant!.Update);
        Assert.Null(participant.Blockers);
        Assert.Equal("Talk about the _schema_", participant.ParkingLot);
        Assert.Equal(BoardTestContext.Now, participant.UpdateSavedUtc);
    }

    [Fact]
    public async Task SaveUpdateAsync_DeletesTheEntryWhenEveryBoxIsEmptyAndNoAttendanceIsRecorded()
    {
        BoardTestContext context = new();
        Person person = await context.AddMemberAsync("Ada", "Lovelace");
        await context.Service.SaveUpdateAsync(UpdateFor(context, person, "Done the migration."));

        BoardParticipantDto? participant = await context.Service.SaveUpdateAsync(UpdateFor(context, person, "   "));
        StandupEntryPair stored = await context.Entries.GetCurrentAndPriorAsync(context.Standup.Id, person.Id, BoardTestContext.Today);

        Assert.Null(participant!.Update);
        Assert.Null(participant.UpdateSavedUtc);
        Assert.Null(stored.Current);
    }

    [Fact]
    public async Task SaveUpdateAsync_KeepsAttendanceWhenEveryBoxIsEmpty()
    {
        BoardTestContext context = new();
        Person person = await context.AddMemberAsync("Ada", "Lovelace");
        await context.Service.AdvanceAsync(context.Standup.Id, BoardTestContext.Today, person.Id);
        await context.Service.SaveUpdateAsync(UpdateFor(context, person, "Done the migration."));

        BoardParticipantDto? participant = await context.Service.SaveUpdateAsync(UpdateFor(context, person, null));
        StandupEntryPair stored = await context.Entries.GetCurrentAndPriorAsync(context.Standup.Id, person.Id, BoardTestContext.Today);

        Assert.Equal(AttendanceState.Available, participant!.State);
        Assert.Null(participant.UpdateSavedUtc);
        Assert.Equal(AttendanceState.Available, stored.Current!.State);
        Assert.False(stored.Current.HasContent);
    }

    [Fact]
    public async Task GetBoardAsync_NumbersParticipantsByTheirTurnAtThePreviousStandup()
    {
        BoardTestContext context = new();
        Person early = await context.AddMemberAsync("Ada", "Lovelace");
        Person late = await context.AddMemberAsync("Grace", "Hopper");
        Person absent = await context.AddMemberAsync("Alan", "Turing");

        await PresentedYesterdayAsync(context, early, BoardTestContext.Now.AddDays(-1));
        await PresentedYesterdayAsync(context, late, BoardTestContext.Now.AddDays(-1).AddMinutes(4));

        StandupBoardDto board = await context.Service.GetBoardAsync(context.Standup.Id, BoardTestContext.Today);

        Assert.Equal(1, board.PriorTurnFor(early.Id));
        Assert.Equal(2, board.PriorTurnFor(late.Id));
        Assert.Null(board.PriorTurnFor(absent.Id));
    }

    private static ParticipantUpdateDto UpdateFor(BoardTestContext context, Person person, string? update) => new()
    {
        StandupId = context.Standup.Id,
        PersonId = person.Id,
        MeetingDate = BoardTestContext.Today,
        Update = update,
    };

    private static Task PresentedYesterdayAsync(BoardTestContext context, Person person, DateTimeOffset presentedUtc) =>
        context.Entries.UpsertAsync(new StandupEntry
        {
            StandupId = context.Standup.Id,
            PersonId = person.Id,
            MeetingDate = BoardTestContext.Yesterday,
            State = AttendanceState.Presented,
            PresentedUtc = presentedUtc,
        });

    [Fact]
    public async Task GetPresentedDatesAsync_ReturnsOnlyDatesSomeonePresentedOn()
    {
        BoardTestContext context = new();
        Person person = await context.AddMemberAsync("Ada", "Lovelace");

        // Presented yesterday, only marked available today: today is not a finished standup and must not be marked.
        await context.Entries.UpsertAsync(new StandupEntry
        {
            StandupId = context.Standup.Id,
            PersonId = person.Id,
            MeetingDate = BoardTestContext.Yesterday,
            State = AttendanceState.Presented,
            PresentedUtc = BoardTestContext.Now,
        });
        await context.Entries.UpsertAsync(new StandupEntry
        {
            StandupId = context.Standup.Id,
            PersonId = person.Id,
            MeetingDate = BoardTestContext.Today,
            State = AttendanceState.Available,
            MarkedAvailableUtc = BoardTestContext.Now,
        });

        IReadOnlyCollection<DateOnly> dates = await context.Service.GetPresentedDatesAsync(context.Standup.Id, BoardTestContext.Today.AddDays(-7), BoardTestContext.Today);

        Assert.Equal([BoardTestContext.Yesterday], dates);
    }

    [Fact]
    public async Task GetPresentedDatesAsync_ExcludesDatesOutsideTheRange()
    {
        BoardTestContext context = new();
        Person person = await context.AddMemberAsync("Ada", "Lovelace");

        await context.Entries.UpsertAsync(new StandupEntry
        {
            StandupId = context.Standup.Id,
            PersonId = person.Id,
            MeetingDate = BoardTestContext.Today.AddDays(-30),
            State = AttendanceState.Presented,
            PresentedUtc = BoardTestContext.Now,
        });

        IReadOnlyCollection<DateOnly> dates = await context.Service.GetPresentedDatesAsync(context.Standup.Id, BoardTestContext.Today.AddDays(-7), BoardTestContext.Today);

        Assert.Empty(dates);
    }

    [Fact]
    public async Task SaveUpdateAsync_IgnoresSomeoneWhoIsNotOnTheRoster()
    {
        BoardTestContext context = new();
        await context.AddMemberAsync("Ada", "Lovelace");

        BoardParticipantDto? participant = await context.Service.SaveUpdateAsync(new ParticipantUpdateDto
        {
            StandupId = context.Standup.Id,
            PersonId = Guid.CreateVersion7(),
            MeetingDate = BoardTestContext.Today,
            Update = "Not my standup.",
        });

        Assert.Null(participant);
    }

    [Fact]
    public async Task GetBoardAsync_OffersTheLeaderRosterWithoutPuttingItInAColumn()
    {
        BoardTestContext context = new();
        await context.AddMemberAsync("Ada", "Lovelace");
        Person leader = await context.AddMemberAsync("Grace", "Hopper", RosterRole.Leader);

        StandupBoardDto board = await context.Service.GetBoardAsync(context.Standup.Id, BoardTestContext.Today);

        Assert.Equal(leader.Id, Assert.Single(board.Leaders).PersonId);
        Assert.Equal("Ada Lovelace", Assert.Single(board.Participants, participant => participant.Kind == AttendeeKind.Presenter).DisplayName);
        Assert.Null(board.LeaderPersonId);
    }

    [Fact]
    public async Task SetLeaderAsync_RecordsTheLeaderAgainstThatDateAlone()
    {
        BoardTestContext context = new();
        Person leader = await context.AddMemberAsync("Grace", "Hopper", RosterRole.Leader);
        await context.Service.AdvanceAsync(context.Standup.Id, BoardTestContext.Today, leader.Id);

        Assert.True(await context.Service.SetLeaderAsync(context.Standup.Id, BoardTestContext.Today, leader.Id));

        StandupBoardDto today = await context.Service.GetBoardAsync(context.Standup.Id, BoardTestContext.Today);
        StandupBoardDto yesterday = await context.Service.GetBoardAsync(context.Standup.Id, BoardTestContext.Yesterday);

        Assert.Equal(leader.Id, today.LeaderPersonId);
        Assert.Null(yesterday.LeaderPersonId);
    }

    [Fact]
    public async Task SetLeaderAsync_ClearsTheLeaderWhenNobodyIsPicked()
    {
        BoardTestContext context = new();
        Person leader = await context.AddMemberAsync("Grace", "Hopper", RosterRole.Leader);
        await context.Service.AdvanceAsync(context.Standup.Id, BoardTestContext.Today, leader.Id);

        await context.Service.SetLeaderAsync(context.Standup.Id, BoardTestContext.Today, leader.Id);
        Assert.True(await context.Service.SetLeaderAsync(context.Standup.Id, BoardTestContext.Today, null));

        StandupBoardDto board = await context.Service.GetBoardAsync(context.Standup.Id, BoardTestContext.Today);

        Assert.Null(board.LeaderPersonId);
    }

    [Fact]
    public async Task MarkingTheSprintLeaderAsHere_RecordsThemAsLeading_WhenNobodyLeadsTheDateYet()
    {
        BoardTestContext context = new();
        Person sprintLeader = await context.AddMemberAsync("Ada", "Lovelace");
        Person rosterLeader = await context.AddMemberAsync("Grace", "Hopper", RosterRole.Leader);
        await AddSprintLedByAsync(context, sprintLeader);

        BoardParticipantDto? marked = await context.Service.AdvanceAsync(context.Standup.Id, BoardTestContext.Today, sprintLeader.Id);
        StandupBoardDto board = await context.Service.GetBoardAsync(context.Standup.Id, BoardTestContext.Today);

        Assert.NotNull(marked);
        Assert.Equal(sprintLeader.Id, board.LeaderPersonId);
        Assert.Contains(board.LeaderCandidates, candidate => candidate.PersonId == sprintLeader.Id);
        Assert.DoesNotContain(board.LeaderCandidates, candidate => candidate.PersonId == rosterLeader.Id);
    }

    [Fact]
    public async Task MarkingTheSprintLeaderAsHere_KeepsTheLeaderAlreadyPicked()
    {
        BoardTestContext context = new();
        Person sprintLeader = await context.AddMemberAsync("Ada", "Lovelace");
        Person rosterLeader = await context.AddMemberAsync("Grace", "Hopper", RosterRole.Leader);
        await AddSprintLedByAsync(context, sprintLeader);
        await context.Service.AdvanceAsync(context.Standup.Id, BoardTestContext.Today, rosterLeader.Id);
        await context.Service.SetLeaderAsync(context.Standup.Id, BoardTestContext.Today, rosterLeader.Id);

        await context.Service.AdvanceAsync(context.Standup.Id, BoardTestContext.Today, sprintLeader.Id);
        StandupBoardDto board = await context.Service.GetBoardAsync(context.Standup.Id, BoardTestContext.Today);

        Assert.Equal(rosterLeader.Id, board.LeaderPersonId);
    }

    [Fact]
    public async Task SetLeaderAsync_AcceptsTheSprintLeaderOffTheLeaderRoster_AndKeepsThemWhenThePickIsLimitedToTheRoster()
    {
        BoardTestContext context = new();
        Person sprintLeader = await context.AddMemberAsync("Ada", "Lovelace");
        await AddSprintLedByAsync(context, sprintLeader);
        await context.Service.AdvanceAsync(context.Standup.Id, BoardTestContext.Today, sprintLeader.Id);
        await context.Service.SetLeaderAsync(context.Standup.Id, BoardTestContext.Today, null);

        Assert.True(await context.Service.SetLeaderAsync(context.Standup.Id, BoardTestContext.Today, sprintLeader.Id));
        await context.Service.SetAnyAttendeeCanLeadAsync(context.Standup.Id, BoardTestContext.Today, true);

        Assert.Equal(sprintLeader.Id, await context.Service.SetAnyAttendeeCanLeadAsync(context.Standup.Id, BoardTestContext.Today, false));
    }

    [Fact]
    public async Task WithParticipant_MatchesTheServiceForTheSprintLeader()
    {
        BoardTestContext context = new();
        Person sprintLeader = await context.AddMemberAsync("Ada", "Lovelace");
        await AddSprintLedByAsync(context, sprintLeader);
        StandupBoardDto before = await context.Service.GetBoardAsync(context.Standup.Id, BoardTestContext.Today);

        BoardParticipantDto? marked = await context.Service.AdvanceAsync(context.Standup.Id, BoardTestContext.Today, sprintLeader.Id);

        Assert.Equal(sprintLeader.Id, before.WithParticipant(marked!).LeaderPersonId);
    }

    [Fact]
    public async Task SetLeaderAsync_RefusesAnyoneOffTheLeaderRoster()
    {
        BoardTestContext context = new();
        Person presenter = await context.AddMemberAsync("Ada", "Lovelace");

        Assert.False(await context.Service.SetLeaderAsync(context.Standup.Id, BoardTestContext.Today, presenter.Id));

        StandupBoardDto board = await context.Service.GetBoardAsync(context.Standup.Id, BoardTestContext.Today);

        Assert.Null(board.LeaderPersonId);
    }

    [Fact]
    public async Task SetLeaderAsync_AcceptsSomeoneOnBothRosters()
    {
        BoardTestContext context = new();
        Person person = await context.AddMemberAsync("Ada", "Lovelace");
        await context.AddMemberAsync(person, RosterRole.Leader);
        await context.Service.AdvanceAsync(context.Standup.Id, BoardTestContext.Today, person.Id);

        Assert.True(await context.Service.SetLeaderAsync(context.Standup.Id, BoardTestContext.Today, person.Id));

        StandupBoardDto board = await context.Service.GetBoardAsync(context.Standup.Id, BoardTestContext.Today);

        Assert.Equal(person.Id, board.LeaderPersonId);
        Assert.Single(board.Participants);
    }
}
