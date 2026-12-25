using System.Data;
using Microsoft.Data.SqlClient;

namespace Energy.Data.Import;

/// <summary>
/// Streams rows into SQL Server with SqlBulkCopy. EF Core's SaveChanges sends one INSERT per row (batched),
/// which takes minutes for a million readings; bulk copy takes seconds.
/// </summary>
public static class BulkWriter
{
    /// <summary>
    /// At least 102,400 rows per batch, so SQL Server compresses each batch straight into the columnstore
    /// index instead of leaving it in the uncompressed delta store.
    /// </summary>
    private const int BatchSize = 200_000;

    public static async Task<long> WriteAsync<T>(
        SqlConnection connection,
        string table,
        IReadOnlyList<(string Name, Type Type, Func<T, object> Value)> columns,
        IEnumerable<T> rows,
        CancellationToken cancellationToken)
    {
        using var bulk = new SqlBulkCopy(connection, SqlBulkCopyOptions.TableLock | SqlBulkCopyOptions.CheckConstraints, null)
        {
            DestinationTableName = table,
            BatchSize = BatchSize,
            BulkCopyTimeout = 0,
        };

        using var buffer = new DataTable();
        foreach (var (name, type, _) in columns)
        {
            buffer.Columns.Add(name, type);
            bulk.ColumnMappings.Add(name, name);
        }

        long written = 0;
        var values = new object[columns.Count];
        foreach (var row in rows)
        {
            for (var i = 0; i < columns.Count; i++)
            {
                values[i] = columns[i].Value(row);
            }

            buffer.Rows.Add(values);
            if (buffer.Rows.Count == BatchSize)
            {
                written += await FlushAsync(bulk, buffer, cancellationToken);
            }
        }

        return written + await FlushAsync(bulk, buffer, cancellationToken);
    }

    private static async Task<int> FlushAsync(SqlBulkCopy bulk, DataTable buffer, CancellationToken cancellationToken)
    {
        var count = buffer.Rows.Count;
        if (count > 0)
        {
            await bulk.WriteToServerAsync(buffer, cancellationToken);
            buffer.Clear();
        }

        return count;
    }
}
