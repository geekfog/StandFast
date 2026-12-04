using StandFast.Application.Dtos;
using StandFast.Application.Services;
using StandFast.Application.Tests.Fakes;
using StandFast.Domain.Abstractions;
using StandFast.Domain.Entities;
using StandFast.Domain.Enums;

namespace StandFast.Application.Tests.Services;

public sealed class OrganizationSettingsServiceTests
{
    private readonly InMemoryOrganizationSettingsRepository repository = new();
    private readonly OrganizationSettingsService service;

    public OrganizationSettingsServiceTests() => service = new OrganizationSettingsService(repository, new FixedClock(BoardTestContext.Now), new RecordingAuditLog());

    [Fact]
    public async Task NothingSaved_ReadsTheDefault_WhichKeepsTheStarredPersonInTheirSortedPlaceInEverySection()
    {
        OrganizationSettingsDto settings = await service.GetAsync();

        Assert.Empty(settings.SelfFirstSections);
        Assert.All(Enum.GetValues<AttendanceState>(), section => Assert.False(settings.ListsSelfFirst(section)));
    }

    [Fact]
    public async Task TurningOnSelfFirst_AppliesToThatSectionOnly_AndCanBeTurnedOffAgain()
    {
        await service.SetSelfFirstAsync(AttendanceState.Roster, true);
        await service.SetSelfFirstAsync(AttendanceState.Presented, true);
        Assert.Equal([AttendanceState.Roster, AttendanceState.Presented], (await service.GetAsync()).SelfFirstSections.Order());

        await service.SetSelfFirstAsync(AttendanceState.Roster, false);
        Assert.Equal([AttendanceState.Presented], (await service.GetAsync()).SelfFirstSections);
    }

    private sealed class InMemoryOrganizationSettingsRepository : IOrganizationSettingsRepository
    {
        private OrganizationSettings? settings;

        public Task<OrganizationSettings?> GetAsync(CancellationToken cancellationToken = default) => Task.FromResult(settings);

        public Task UpsertAsync(OrganizationSettings organizationSettings, CancellationToken cancellationToken = default)
        {
            settings = organizationSettings;
            return Task.CompletedTask;
        }
    }
}
