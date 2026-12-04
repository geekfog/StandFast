using StandFast.Domain.Enums;

namespace StandFast.Application.Dtos;

/// <param name="SelfFirstSections">Board sections that list the signed-in user's own card first rather than in its sorted place.</param>
public sealed record OrganizationSettingsDto(IReadOnlySet<AttendanceState> SelfFirstSections)
{
    /// <summary>What the organization runs with until a setting is saved.</summary>
    public static readonly OrganizationSettingsDto Default = new(new HashSet<AttendanceState>());

    /// <summary>Whether <paramref name="section"/> lists the signed-in user's own card first.</summary>
    public bool ListsSelfFirst(AttendanceState section) => SelfFirstSections.Contains(section);
}
