using System.Buffers.Text;
using System.Text;
using Azure.Data.Tables;

namespace StandFast.Infrastructure.Storage;

/// <summary>Submits table writes as transactions, split to fit the table service's limits. Each transaction is all-or-nothing; a set that needs more than one is not.</summary>
public static class TableTransactions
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

    /// <summary>Groups the actions by partition and submits each group in as few transactions as the limits allow.</summary>
    public static async Task SubmitAsync(TableClient client, IEnumerable<TableTransactionAction> actions, CancellationToken cancellationToken)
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

    /// <summary>
    /// Binary is sent as base64 and text as UTF-8, so those are measured; every other value gets <see cref="FixedValueEncodedBytes"/>. A typed entity
    /// is counted as one fixed value, which suits the small rows written that way.
    /// </summary>
    private static long EncodedBytes(ITableEntity entity) => entity is not TableEntity columns ? FixedValueEncodedBytes : columns.Sum(column =>
        (long)Encoding.UTF8.GetByteCount(column.Key) + column.Value switch
        {
            byte[] bytes => Base64.GetMaxEncodedToUtf8Length(bytes.Length),
            BinaryData binary => Base64.GetMaxEncodedToUtf8Length(binary.ToMemory().Length),
            string text => Encoding.UTF8.GetByteCount(text),
            _ => FixedValueEncodedBytes,
        });
}
