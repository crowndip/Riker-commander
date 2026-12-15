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
        CancellationToken cancellationToken = default) =>
        ReadPageAsync(databasePath, objectName, offset, pageSize, null, cancellationToken);

    public Task<DatabaseTablePage> ReadPageAsync(string databasePath, string objectName, long offset, int pageSize,
        DatabaseTableSort sort, CancellationToken cancellationToken = default)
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
            var orderBy = string.Empty;
            if (sort is not null)
            {
                using var schema = connection.CreateCommand();
                schema.CommandText = $"SELECT * FROM {QuoteIdentifier(canonicalName)} LIMIT 0";
                using var schemaReader = schema.ExecuteReader();
                ArgumentOutOfRangeException.ThrowIfNegative(sort.ColumnIndex);
                ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(sort.ColumnIndex, schemaReader.FieldCount);
                // A validated column position handles unusual or duplicate names without interpolating identifiers.
                orderBy = " ORDER BY " + (sort.ColumnIndex + 1).ToString(CultureInfo.InvariantCulture) +
                          (sort.Descending ? " DESC" : " ASC");
            }
            using var command = connection.CreateCommand();
            command.CommandText = $"SELECT * FROM {QuoteIdentifier(canonicalName)}{orderBy} LIMIT $limit OFFSET $offset";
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

    public Task<DatabaseContentSearchResult> SearchContentAsync(string databasePath, string text, bool matchCase,
        int maxMatches = int.MaxValue, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrEmpty(text);
        ArgumentOutOfRangeException.ThrowIfLessThan(maxMatches, 1);

        return Task.Run(() =>
        {
            try
            {
                return Execute(databasePath, cancellationToken, connection =>
                {
                    var tables = new List<DatabaseObjectInfo>();
                    using (var command = connection.CreateCommand())
                    {
                        command.CommandText = "SELECT m.name, m.sql FROM sqlite_master m " +
                            "JOIN pragma_table_list p ON p.name = m.name AND p.schema = 'main' " +
                            "WHERE p.type IN ('table', 'virtual') AND substr(m.name, 1, 7) <> 'sqlite_' " +
                            "ORDER BY m.name";
                        using var reader = command.ExecuteReader();
                        while (reader.Read())
                        {
                            cancellationToken.ThrowIfCancellationRequested();
                            var name = reader.GetString(0);
                            tables.Add(new DatabaseObjectInfo(name, DatabaseObjectKind.Table, name,
                                reader.IsDBNull(1) ? null : reader.GetString(1)));
                        }
                    }

                    var matches = new List<DatabaseContentMatch>();
                    var issues = new List<DatabaseSearchIssue>();
                    foreach (var table in tables)
                    {
                        cancellationToken.ThrowIfCancellationRequested();
                        try
                        {
                            var match = SearchTable(connection, table, text, matchCase, cancellationToken);
                            if (match != null)
                            {
                                matches.Add(match);
                                if (matches.Count == maxMatches)
                                {
                                    break;
                                }
                            }
                        }
                        catch (SqliteException exception) when (!cancellationToken.IsCancellationRequested)
                        {
                            issues.Add(new DatabaseSearchIssue(table.Name, exception.Message));
                        }
                    }

                    return new DatabaseContentSearchResult(matches, issues);
                });
            }
            catch (SqliteException exception)
            {
                throw new InvalidDataException("SQLite content could not be searched: " + exception.Message, exception);
            }
        }, cancellationToken);
    }

    private static DatabaseContentMatch SearchTable(SqliteConnection connection, DatabaseObjectInfo table,
        string text, bool matchCase, CancellationToken cancellationToken)
    {
        using var command = connection.CreateCommand();
        command.CommandText = $"SELECT * FROM {QuoteIdentifier(table.Name)}";
        using var reader = command.ExecuteReader();
        var comparison = matchCase ? StringComparison.Ordinal : StringComparison.OrdinalIgnoreCase;
        while (reader.Read())
        {
            cancellationToken.ThrowIfCancellationRequested();
            for (var index = 0; index < reader.FieldCount; index++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (reader.IsDBNull(index) || reader.GetFieldType(index) == typeof(byte[]))
                {
                    continue;
                }

                var content = Convert.ToString(reader.GetValue(index), CultureInfo.InvariantCulture);
                var position = content.IndexOf(text, comparison);
                if (position >= 0)
                {
                    var start = Math.Max(0, position - 40);
                    var length = (int) Math.Min(content.Length - start, (long) position - start + text.Length + 60);
                    var preview = new StringBuilder();
                    if (start > 0)
                    {
                        preview.Append("...");
                    }
                    foreach (var character in content.AsSpan(start, length))
                    {
                        preview.Append(char.IsControl(character) ? ' ' : character);
                    }
                    if (start + length < content.Length)
                    {
                        preview.Append("...");
                    }

                    return new DatabaseContentMatch(table, reader.GetName(index), preview.ToString());
                }
            }
        }

        return null;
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
