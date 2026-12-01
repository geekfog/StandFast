using System.Globalization;
using Azure.Data.Tables;
using StandFast.Domain.Common;

namespace StandFast.Infrastructure.TableEntities;

/// <summary>
/// Storage shape for an image in task notes, one row per image in its owner's partition. The row is an untyped <see cref="TableEntity"/>, because the
/// content is split across as many numbered binary columns as it needs, each up to <see cref="DomainLimits.StorageBinaryPropertyMaxBytes"/>.
/// </summary>
public static class TaskImageColumns
{
    public const string ContentType = nameof(ContentType);

    public const string CreatedUtc = nameof(CreatedUtc);

    private const string ContentPartPrefix = "Content";

    private const string ContentPartNumberFormat = "D2";

    /// <summary>What listing images reads, which leaves the content in storage.</summary>
    public static readonly IReadOnlyList<string> Listed = [nameof(ITableEntity.PartitionKey), nameof(ITableEntity.RowKey), ContentType, CreatedUtc];

    /// <summary>The column holding one part of the content, numbered from zero in the order the parts join.</summary>
    public static string ContentPart(int index) => string.Concat(ContentPartPrefix, index.ToString(ContentPartNumberFormat, CultureInfo.InvariantCulture));
}
