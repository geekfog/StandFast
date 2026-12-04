using Azure;
using Azure.Data.Tables;

namespace StandFast.Infrastructure.TableEntities;

public sealed class OrganizationSettingsTableEntity : ITableEntity
{
    public string PartitionKey { get; set; } = string.Empty;

    public string RowKey { get; set; } = string.Empty;

    public DateTimeOffset? Timestamp { get; set; }

    public ETag ETag { get; set; }

    /// <summary>Names of the board sections that list the signed-in user's own card first, comma-separated. Null on a row saved before the setting was per section.</summary>
    public string? SelfFirstSections { get; set; }

    /// <summary>Read only, from a row saved when one setting covered every board section: true lists the user's own card first in all of them.</summary>
    public bool? SelfFirstOnBoard { get; set; }

    public DateTimeOffset CreatedUtc { get; set; }

    public DateTimeOffset? ModifiedUtc { get; set; }
}
