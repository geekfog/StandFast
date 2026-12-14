using StandFast.Domain.Common;

namespace StandFast.Application.Tests.Domain;

public sealed class MeetingLeaderTests
{
    private static readonly Guid Ada = Guid.CreateVersion7();
    private static readonly Guid Grace = Guid.CreateVersion7();

    [Theory]
    [InlineData(false, false, true, true, true)]
    [InlineData(true, false, true, true, false)]
    [InlineData(false, true, true, true, false)]
    [InlineData(false, false, true, false, false)]
    public void AfterAttendanceChange_LetsTheSprintLeaderTakeAnOpenLead_OnlyOnArriving(bool graceLeads, bool wasAttending, bool attending, bool adaLeadsSprint, bool adaLeads)
    {
        Guid? leader = MeetingLeader.AfterAttendanceChange(graceLeads ? Grace : null, Ada, wasAttending, attending, adaLeadsSprint ? Ada : null);

        Assert.Equal(adaLeads ? Ada : graceLeads ? Grace : null, leader);
    }

    [Fact]
    public void AfterAttendanceChange_ClearsALeaderWhoStopsAttending() =>
        Assert.Null(MeetingLeader.AfterAttendanceChange(Ada, Ada, wasAttending: true, attending: false, sprintLeaderPersonId: Ada));
}
