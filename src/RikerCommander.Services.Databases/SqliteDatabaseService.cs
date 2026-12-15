using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Data.Sqlite;
using RikerCommander.Services.Abstractions.Databases;
using RikerCommander.Services.Abstractions.Models.Databases;

namespace RikerCommander.Services.Databases;

public sealed class SqliteDatabaseService : ISqliteDatabaseService
{
    public const int MaximumPageSize = 10_000;
    public const int MaximumCellLength = 1_000;

    private static readonly byte[] Header = Encoding.ASCII.GetBytes("SQLite format 3\0");

    public bool IsSqliteDatabase(string databasePath)
    {
        if (string.IsNullOrEmpty(databasePath))
        {
            return false;
        }

        try
        {
            using var stream = new FileStream(databasePath, FileMode.Open, FileAccess.Read,
                FileShare.ReadWrite | FileShare.Delete);
            Span<byte> buffer = stackalloc byte[16];
            var read = 0;
            while (read < buffer.Length)
            {
                var count = stream.Read(buffer[read..]);
                if (count == 0)
                {
                    return false;
                }
                read += count;
            }

            return buffer.SequenceEqual(Header);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or
                                              ArgumentException or NotSupportedException)
        {
            return false;
        }
    }

    public Task<IReadOnlyList<DatabaseObjectInfo>> ListObjectsAsync(string databasePath,
        CancellationToken cancellationToken = default) =>
        Task.Run(() => Execute(databasePath, cancellationToken, connection =>
        {
            using var command = connection.CreateCommand();
            command.CommandText =
                "SELECT type, name, tbl_name, sql FROM sqlite_master " +
                "WHERE type IN ('table', 'view', 'index', 'trigger') ORDER BY name";
            using var reader = command.ExecuteReader();
            var objects = new List<DatabaseObjectInfo>();
            while (reader.Read())
            {
                cancellationToken.ThrowIfCancellationRequested();
                var kind = reader.GetString(0) switch
                {
                    "table" => DatabaseObjectKind.Table,
                    "view" => DatabaseObjectKind.View,
                    "index" => DatabaseObjectKind.Index,
                    _ => DatabaseObjectKind.Trigger
                };
                objects.Add(new DatabaseObjectInfo(
                    reader.GetString(1),
                    kind,
                    reader.IsDBNull(2) ? null : reader.GetString(2),
                    reader.IsDBNull(3) ? null : reader.GetString(3)));
            }

            return (IReadOnlyList<DatabaseObjectInfo>) objects;
        }), cancellationToken);

    public Task<DatabaseTablePage> ReadPageAsync(string databasePath, string objectName, long offset, int pageSize,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrEmpty(objectName))
        {
            throw new ArgumentException("A table or view name is required.", nameof(objectName));
        }
        ArgumentOutOfRangeException.ThrowIfNegative(offset);
        ArgumentOutOfRangeException.ThrowIfLessThan(pageSize, 1);
        pageSize = Math.Min(pageSize, MaximumPageSize);

        return Task.Run(() => Execute(databasePath, cancellationToken, connection =>
        {
            var canonicalName = ResolveTableOrView(connection, objectName);
            using var command = connection.CreateCommand();
            command.CommandText = $"SELECT * FROM {QuoteIdentifier(canonicalName)} LIMIT $limit OFFSET $offset";
            command.Parameters.AddWithValue("$limit", pageSize + 1);
            command.Parameters.AddWithValue("$offset", offset);
            using var reader = command.ExecuteReader();

            var columns = new string[reader.FieldCount];
            for (var index = 0; index < columns.Length; index++)
            {
                columns[index] = reader.GetName(index);
            }

            var rows = new List<IReadOnlyList<string>>();
            var hasMore = false;
            while (reader.Read())
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (rows.Count == pageSize)
                {
                    hasMore = true;
                    break;
                }

                var row = new string[columns.Length];
                for (var index = 0; index < row.Length; index++)
                {
                    row[index] = FormatValue(reader, index);
                }
                rows.Add(row);
            }

            return new DatabaseTablePage(columns, rows, offset, hasMore);
        }), cancellationToken);
    }

    internal static string QuoteIdentifier(string identifier) => "\"" + identifier.Replace("\"", "\"\"") + "\"";

    private static string ResolveTableOrView(SqliteConnection connection, string objectName)
    {
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT name FROM sqlite_master WHERE type IN ('table', 'view') AND name = $name";
        command.Parameters.AddWithValue("$name", objectName);
        return command.ExecuteScalar() as string ??
               throw new InvalidOperationException($"'{objectName}' is not a table or view in this database.");
    }

    private static string FormatValue(SqliteDataReader reader, int ordinal)
    {
        if (reader.IsDBNull(ordinal))
        {
            return "NULL";
        }

        var type = reader.GetFieldType(ordinal);
        if (type == typeof(byte[]))
        {
            return $"<BLOB {reader.GetBytes(ordinal, 0, null, 0, 0):N0} bytes>";
        }
        if (type == typeof(long))
        {
            return reader.GetInt64(ordinal).ToString(CultureInfo.InvariantCulture);
        }
        if (type == typeof(double))
        {
            return reader.GetDouble(ordinal).ToString("R", CultureInfo.InvariantCulture);
        }

        var text = reader.GetString(ordinal);
        if (text.Length > MaximumCellLength)
        {
            text = text[..MaximumCellLength] + "…";
        }

        return text.ReplaceLineEndings(" ↵ ");
    }

    private static T Execute<T>(string databasePath, CancellationToken cancellationToken,
        Func<SqliteConnection, T> action)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (!IsExistingFile(databasePath))
        {
            throw new FileNotFoundException("The database file was not found.", databasePath);
        }

        var connectionString = new SqliteConnectionStringBuilder
        {
            DataSource = databasePath,
            Mode = SqliteOpenMode.ReadOnly,
            Pooling = false
        }.ToString();
        using var connection = new SqliteConnection(connectionString);
        connection.Open();
        using (var pragma = connection.CreateCommand())
        {
            pragma.CommandText = "PRAGMA query_only = ON";
            pragma.ExecuteNonQuery();
        }

        using var registration = cancellationToken.Register(() =>
        {
            var handle = connection.Handle;
            if (handle is not null)
            {
                SQLitePCL.raw.sqlite3_interrupt(handle);
            }
        });
        try
        {
            return action(connection);
        }
        catch (SqliteException) when (cancellationToken.IsCancellationRequested)
        {
            throw new OperationCanceledException(cancellationToken);
        }
    }

    private static bool IsExistingFile(string path) => !string.IsNullOrEmpty(path) && File.Exists(path);
}
