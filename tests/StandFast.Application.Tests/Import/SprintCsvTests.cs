using StandFast.Application.Dtos;
using StandFast.Application.Import;

namespace StandFast.Application.Tests.Import;

/// <summary>Reading the sprint dialog's bulk-add text.</summary>
public sealed class SprintCsvTests
{
    private static readonly Guid StandupId = Guid.CreateVersion7();

    private static readonly StandupMemberDto Alex = Member("Alex Morgan", "alex@example.com");

    private static readonly IReadOnlyList<StandupMemberDto> Members = [Alex, Member("Sam Lee", "sam.one@example.com"), Member("Sam Lee", "sam.two@example.com")];

    private static StandupMemberDto Member(string name, string email) => new(StandupId, Guid.CreateVersion7(), name, email, 0, true);

    [Fact]
    public void Parse_SkipsAHeaderAndBlankLines_AndKeepsQuotedCommasAndLineBreaksInTheNote()
    {
        const string text = "Sprint Name, Start Date, End Date, Sprint Leader, Note\r\n\r\nSprint 30, 2027-01-04, 2027-01-15, , \"Freeze, then **release**\nThursday\"\nSprint 31,1/18/2027,1/29/2027";

        SprintCsvResult result = SprintCsv.Parse(text, StandupId, Members);

        Assert.Empty(result.Errors);
        Assert.Equal(["Sprint 30", "Sprint 31"], result.Sprints.Select(sprint => sprint.Name));
        Assert.Equal("Freeze, then **release**\nThursday", result.Sprints[0].Note);
        Assert.Equal((new DateOnly(2027, 1, 18), new DateOnly(2027, 1, 29)), (result.Sprints[1].StartDate!.Value, result.Sprints[1].EndDate!.Value));
        Assert.All(result.Sprints, sprint => Assert.Equal(StandupId, sprint.StandupId));
    }

    [Fact]
    public void Parse_ReportsEachUnreadableLineByNumber()
    {
        const string text = "Sprint 30, 2027-01-04, 2027-01-15\nSprint 31, soon, 2027-01-29\n, 2027-02-01, 2027-02-12\nSprint 33";

        SprintCsvResult result = SprintCsv.Parse(text, StandupId, Members);

        Assert.Single(result.Sprints);
        Assert.Collection(
            result.Errors,
            error => Assert.StartsWith("Line 2: Start Date \"soon\"", error),
            error => Assert.StartsWith("Line 3: Sprint Name is empty.", error),
            error => Assert.StartsWith("Line 4: expected 3 to 5 values", error));
    }

    [Fact]
    public void Parse_ReadsTheExampleItShows()
    {
        SprintCsvResult result = SprintCsv.Parse(SprintCsv.Example(Alex.DisplayName), StandupId, Members);

        Assert.Empty(result.Errors);
        Assert.Equal(2, result.Sprints.Count);
        Assert.Equal(Alex.PersonId, result.Sprints[0].LeaderPersonId);
    }

    [Fact]
    public void Parse_MatchesTheLeaderByNameOrEmail_AndReportsUnknownOrAmbiguousLeaders()
    {
        const string text = "S1, 2027-01-04, 2027-01-15, alex morgan\nS2, 2027-01-18, 2027-01-29, ALEX@example.com, Kickoff\nS3, 2027-02-01, 2027-02-12, Pat\nS4, 2027-02-15, 2027-02-26, Sam Lee";

        SprintCsvResult result = SprintCsv.Parse(text, StandupId, Members);

        Assert.Equal([Alex.PersonId, Alex.PersonId], result.Sprints.Select(sprint => sprint.LeaderPersonId));
        Assert.Collection(
            result.Errors,
            error => Assert.Equal("Line 3: Sprint Leader \"Pat\" is not an active member of this standup.", error),
            error => Assert.Equal("Line 4: Sprint Leader \"Sam Lee\" matches more than one member; use their email.", error));
    }
}
