using StandFast.Domain.Enums;

namespace StandFast.Domain.Entities;

/// <summary>Settings that apply to everyone in the organization. There is one record; until it is first saved, every setting has its default.</summary>
public sealed class OrganizationSettings
{
    /// <summary>
    /// Board sections that list the signed-in user's own card, the one marked with a star, first rather than in its sorted place. Every other section keeps
    /// it in its sorted place. None by default.
    /// </summary>
    public ISet<AttendanceState> SelfFirstSections { get; set; } = new HashSet<AttendanceState>();

    public DateTimeOffset CreatedUtc { get; set; }

    public DateTimeOffset? ModifiedUtc { get; set; }

    public string? ETag { get; set; }
}
