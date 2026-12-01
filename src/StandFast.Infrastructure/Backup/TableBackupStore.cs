using System.Buffers.Text;
using System.Globalization;
using System.Text;
using Azure;
using Azure.Data.Tables;
using StandFast.Application.Abstractions;
using StandFast.Application.Backup;
using StandFast.Infrastructure.Storage;

namespace StandFast.Infrastructure.Backup;

/// <summary>
/// Copies whole tables in and out as untyped rows. Working in columns rather than through the typed table entities is deliberate: the backup then
/// carries whatever the tables actually hold, so a column added to an entity needs no change here and a backup taken before that column still restores.
/// </summary>
public sealed class TableBackupStore(ITableClientProvider tables) : IBackupStore
{
    /// <summary>Azure Tables allows at most this many actions in one transaction, and every action in it must share a partition key.</summary>
    private const int TransactionBatchSize = 100;

    /// <summary>
    /// Azure Tables refuses a transaction whose request exceeds 4 MiB, which a partition of photos or images in task notes reaches long before
    /// <see cref="TransactionBatchSize"/> rows. Batches are kept under this estimate of their encoded size, leaving room for the request's own framing.
    /// </summary>
    private const long TransactionMaxEncodedBytes = 3 * 1024 * 1024;

    /// <summary>Estimated encoded size of a value that is neither text nor binary, such as a number, date, or guid, with its type annotation.</summary>
    private const int FixedValueEncodedBytes = 64;

    /// <summary>Round-trip formats, so a value read back parses to exactly what was exported.</summary>
    private const string RoundTripNumberFormat = "R";

    private const string RoundTripDateFormat = "O";

    private const string GuidFormat = "D";

    /// <summary>Name of the etag column the table service returns alongside a queried row.</summary>
    private const string ETagColumn = "odata.etag";

    /// <summary>Columns the table service maintains itself. They are neither exported nor written back, because the service assigns them on write.</summary>
    private static readonly string[] ServiceColumns = [nameof(ITableEntity.Timestamp), ETagColumn];

    /// <summary>Clearing a table needs only the keys, so the delete pass asks for nothing else.</summary>
    private static readonly string[] KeyColumns = [nameof(ITableEntity.PartitionKey), nameof(ITableEntity.RowKey)];

    public IReadOnlyList<string> TableNames => StorageNames.DataTables;

    public async Task<IReadOnlyList<BackupTable>> ExportAsync(CancellationToken cancellationToken = default)
    {
        List<BackupTable> exported = [];

        foreach (string logicalName in StorageNames.DataTables)
        {
            TableClient client = await tables.GetAsync(logicalName, cancellationToken);
            List<IReadOnlyDictionary<string, BackupValue>> rows = [];

            await foreach (TableEntity entity in client.QueryAsync<TableEntity>(cancellationToken: cancellationToken))
            {
                rows.Add(ToBackupRow(entity));
            }

            exported.Add(new BackupTable(logicalName, rows));
        }

        return exported;
    }

    /// <summary>
    /// Each table is emptied and then refilled. Azure Tables has no transaction spanning tables or partitions, so the work is done one table and
    /// one partition batch at a time; a failure part-way therefore leaves the remaining tables as they were rather than half-merged.
    /// </summary>
    public async Task<IReadOnlyDictionary<string, int>> ReplaceAsync(IReadOnlyList<BackupTable> backupTables, CancellationToken cancellationToken = default)
    {
        Dictionary<string, int> written = new(StringComparer.Ordinal);

        foreach (string logicalName in StorageNames.DataTables)
        {
            TableClient client = await tables.GetAsync(logicalName, cancellationToken);
            IReadOnlyList<IReadOnlyDictionary<string, BackupValue>> rows =
                backupTables.FirstOrDefault(table => string.Equals(table.Name, logicalName, StringComparison.Ordinal))?.Rows ?? [];

            // The rows are converted before anything is deleted, so a malformed backup is rejected while the table still holds its data.
            List<TableTransactionAction> writes = [.. rows.Select(row => new TableTransactionAction(TableTransactionActionType.UpsertReplace, ToTableEntity(row)))];

            await ClearAsync(client, cancellationToken);
            await SubmitAsync(client, writes, cancellationToken);

            written[logicalName] = rows.Count;
        }

        return written;
    }

    private static async Task ClearAsync(TableClient client, CancellationToken cancellationToken)
    {
        List<TableTransactionAction> deletes = [];

        await foreach (TableEntity entity in client.QueryAsync<TableEntity>(select: KeyColumns, cancellationToken: cancellationToken))
        {
            // ETag.All, because the row is being discarded outright: a concurrent edit must not leave part of the replaced data behind.
            deletes.Add(new TableTransactionAction(TableTransactionActionType.Delete, entity, ETag.All));
        }

        await SubmitAsync(client, deletes, cancellationToken);
    }

    private static async Task SubmitAsync(TableClient client, IEnumerable<TableTransactionAction> actions, CancellationToken cancellationToken)
    {
        foreach (IGrouping<string, TableTransactionAction> partition in actions.GroupBy(action => action.Entity.PartitionKey, StringComparer.Ordinal))
        {
            foreach (List<TableTransactionAction> batch in Batches(partition))
            {
                await client.SubmitTransactionAsync(batch, cancellationToken);
            }
        }
    }

    /// <summary>Consecutive runs of one partition's actions, each within both the row limit and the size limit. A single oversized row still goes alone.</summary>
    private static IEnumerable<List<TableTransactionAction>> Batches(IEnumerable<TableTransactionAction> partition)
    {
        List<TableTransactionAction> batch = [];
        long batchBytes = 0;

        foreach (TableTransactionAction action in partition)
        {
            long actionBytes = EncodedBytes(action.Entity);
            if (batch.Count > 0 && (batch.Count == TransactionBatchSize || batchBytes + actionBytes > TransactionMaxEncodedBytes))
            {
                yield return batch;
                batch = [];
                batchBytes = 0;
            }

            batch.Add(action);
            batchBytes += actionBytes;
        }

        if (batch.Count > 0)
        {
            yield return batch;
        }
    }

    /// <summary>Binary is sent as base64 and text as UTF-8, so those are measured; every other value gets <see cref="FixedValueEncodedBytes"/>.</summary>
    private static long EncodedBytes(ITableEntity entity) => entity is not TableEntity columns ? FixedValueEncodedBytes : columns.Sum(column =>
        (long)Encoding.UTF8.GetByteCount(column.Key) + column.Value switch
        {
            byte[] bytes => Base64.GetMaxEncodedToUtf8Length(bytes.Length),
            BinaryData binary => Base64.GetMaxEncodedToUtf8Length(binary.ToMemory().Length),
            string text => Encoding.UTF8.GetByteCount(text),
            _ => FixedValueEncodedBytes,
        });

    private static IReadOnlyDictionary<string, BackupValue> ToBackupRow(TableEntity entity)
    {
        Dictionary<string, BackupValue> row = new(StringComparer.Ordinal);

        foreach (KeyValuePair<string, object> column in entity)
        {
            if (column.Value is null || ServiceColumns.Contains(column.Key, StringComparer.Ordinal))
            {
                continue;
            }

            row[column.Key] = ToBackupValue(column.Key, column.Value);
        }

        return row;
    }

    private static TableEntity ToTableEntity(IReadOnlyDictionary<string, BackupValue> row)
    {
        TableEntity entity = new();

        foreach (KeyValuePair<string, BackupValue> column in row)
        {
            if (ServiceColumns.Contains(column.Key, StringComparer.Ordinal))
            {
                continue;
            }

            entity[column.Key] = ToStorageValue(column.Key, column.Value);
        }

        foreach (string key in KeyColumns)
        {
            if (!entity.TryGetValue(key, out object? value) || value is not string text || text.Length == 0)
            {
                throw new BackupFormatException($"A row in the backup has no usable {key}, so it cannot be identified in storage.");
            }
        }

        return entity;
    }

    private static BackupValue ToBackupValue(string column, object value) => value switch
    {
        string text => new BackupValue(BackupValueKind.String, text),
        bool flag => new BackupValue(BackupValueKind.Boolean, flag.ToString()),
        int number => new BackupValue(BackupValueKind.Int32, number.ToString(CultureInfo.InvariantCulture)),
        long number => new BackupValue(BackupValueKind.Int64, number.ToString(CultureInfo.InvariantCulture)),
        double number => new BackupValue(BackupValueKind.Double, number.ToString(RoundTripNumberFormat, CultureInfo.InvariantCulture)),
        DateTimeOffset moment => new BackupValue(BackupValueKind.DateTimeOffset, moment.ToString(RoundTripDateFormat, CultureInfo.InvariantCulture)),
        DateTime moment => new BackupValue(BackupValueKind.DateTimeOffset, new DateTimeOffset(moment).ToString(RoundTripDateFormat, CultureInfo.InvariantCulture)),
        Guid id => new BackupValue(BackupValueKind.Guid, id.ToString(GuidFormat)),
        BinaryData binary => new BackupValue(BackupValueKind.Binary, Convert.ToBase64String(binary.ToArray())),
        byte[] bytes => new BackupValue(BackupValueKind.Binary, Convert.ToBase64String(bytes)),
        _ => throw new NotSupportedException($"Column '{column}' holds {value.GetType().Name}, which Azure Table Storage cannot store and a backup therefore cannot carry."),
    };

    private static object ToStorageValue(string column, BackupValue value)
    {
        try
        {
            return value.Kind switch
            {
                BackupValueKind.String => value.Value,
                BackupValueKind.Boolean => bool.Parse(value.Value),
                BackupValueKind.Int32 => int.Parse(value.Value, CultureInfo.InvariantCulture),
                BackupValueKind.Int64 => long.Parse(value.Value, CultureInfo.InvariantCulture),
                BackupValueKind.Double => double.Parse(value.Value, CultureInfo.InvariantCulture),
                BackupValueKind.DateTimeOffset => DateTimeOffset.Parse(value.Value, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind),
                BackupValueKind.Guid => Guid.Parse(value.Value),
                BackupValueKind.Binary => Convert.FromBase64String(value.Value),
                _ => throw new BackupFormatException($"Column '{column}' has a value kind this release does not understand."),
            };
        }
        catch (Exception exception) when (exception is FormatException or OverflowException or ArgumentException)
        {
            throw new BackupFormatException($"Column '{column}' holds '{value.Value}', which is not a valid {value.Kind} value.", exception);
        }
    }
}
