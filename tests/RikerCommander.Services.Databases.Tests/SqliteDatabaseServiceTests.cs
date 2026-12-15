using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Data.Sqlite;
using RikerCommander.Services.Abstractions.Models.Databases;
using Xunit;

namespace RikerCommander.Services.Databases.Tests;

public sealed class SqliteDatabaseServiceTests : IDisposable
{
    private const string WeirdTable = "weird \"name\"; DROP TABLE people; --";

    private readonly string _directory =
        Path.Combine(Path.GetTempPath(), "RikerCommanderSqliteTests", Guid.NewGuid().ToString("N"));
    private readonly SqliteDatabaseService _service = new();
    private readonly string _databasePath;

    public SqliteDatabaseServiceTests()
    {
        Directory.CreateDirectory(_directory);
        _databasePath = Path.Combine(_directory, "sample.db");
        using var connection = new SqliteConnection($"Data Source={_databasePath};Pooling=False");
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = """
            CREATE TABLE people (id INTEGER PRIMARY KEY, name TEXT, score REAL, photo BLOB, note TEXT);
            CREATE INDEX people_name ON people(name);
            CREATE VIEW adults AS SELECT id, name FROM people WHERE id > 1;
            CREATE TRIGGER people_touch AFTER UPDATE ON people BEGIN SELECT 1; END;
            CREATE TABLE "weird ""name""; DROP TABLE people; --" (value TEXT);
            INSERT INTO "weird ""name""; DROP TABLE people; --" VALUES ('safe');
            INSERT INTO people (name, score, photo, note) VALUES ('Ann', 1.5, x'00010203', NULL);
            INSERT INTO people (name, score, photo, note) VALUES ('Bob', NULL, NULL, 'line1
            line2');
            INSERT INTO people (name) VALUES ('Cid'), ('Dee'), ('Eve');
            """;
        command.ExecuteNonQuery();
        command.CommandText = "INSERT INTO people (name, note) VALUES ('Long', $note)";
        command.Parameters.AddWithValue("$note", new string('x', SqliteDatabaseService.MaximumCellLength + 50));
        command.ExecuteNonQuery();
    }

    public void Dispose()
    {
        try
        {
            Directory.Delete(_directory, true);
        }
        catch (IOException)
        {
        }
    }

    [Fact]
    public void IsSqliteDatabaseChecksTheHeaderNotTheExtension()
    {
        var text = Path.Combine(_directory, "Thumbs.db");
        File.WriteAllText(text, "not a database at all");
        var empty = Path.Combine(_directory, "empty.sqlite");
        File.WriteAllBytes(empty, Array.Empty<byte>());

        Assert.True(_service.IsSqliteDatabase(_databasePath));
        Assert.False(_service.IsSqliteDatabase(text));
        Assert.False(_service.IsSqliteDatabase(empty));
        Assert.False(_service.IsSqliteDatabase(Path.Combine(_directory, "missing.db")));
        Assert.False(_service.IsSqliteDatabase(_directory));
        Assert.False(_service.IsSqliteDatabase(null));
    }

    [Fact]
    public async Task ListObjectsReturnsTablesViewsIndexesAndTriggers()
    {
        var objects = await _service.ListObjectsAsync(_databasePath);

        Assert.Contains(objects, item => item is {Name: "people", Kind: DatabaseObjectKind.Table});
        Assert.Contains(objects, item => item is {Name: WeirdTable, Kind: DatabaseObjectKind.Table});
        Assert.Contains(objects, item => item is {Name: "adults", Kind: DatabaseObjectKind.View});
        var index = Assert.Single(objects, item => item.Name == "people_name");
        Assert.Equal(DatabaseObjectKind.Index, index.Kind);
        Assert.Equal("people", index.TableName);
        Assert.StartsWith("CREATE INDEX", index.Sql);
        Assert.Contains(objects, item => item is {Name: "people_touch", Kind: DatabaseObjectKind.Trigger});
    }

    [Fact]
    public async Task ReadPageFormatsValuesAndPagesWithLimitAndOffset()
    {
        var first = await _service.ReadPageAsync(_databasePath, "people", 0, 2);

        Assert.Equal(new[] {"id", "name", "score", "photo", "note"}, first.Columns);
        Assert.True(first.HasMore);
        Assert.Equal(new[] {"1", "Ann", "1.5", "<BLOB 4 bytes>", "NULL"}, first.Rows[0]);
        Assert.Equal(new[] {"2", "Bob", "NULL", "NULL"}, first.Rows[1].Take(4));
        Assert.DoesNotContain('\n', first.Rows[1][4]);
        Assert.Contains("line1", first.Rows[1][4]);

        var last = await _service.ReadPageAsync(_databasePath, "people", 4, 10);
        Assert.False(last.HasMore);
        Assert.Equal(4, last.Offset);
        Assert.Equal(new[] {"Eve", "Long"}, last.Rows.Select(row => row[1]));
        Assert.Equal(SqliteDatabaseService.MaximumCellLength + 1, last.Rows[1][4].Length);
        Assert.EndsWith("…", last.Rows[1][4]);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task SortsTheEntireTableNumericallyBeforePaging(bool descending)
    {
        using (var connection = new SqliteConnection($"Data Source={_databasePath};Pooling=False"))
        {
            connection.Open();
            using var command = connection.CreateCommand();
            command.CommandText = """
                CREATE TABLE numbers(id INTEGER PRIMARY KEY, value INTEGER);
                WITH RECURSIVE n(i) AS (SELECT 1 UNION ALL SELECT i+1 FROM n WHERE i < 601)
                INSERT INTO numbers(id, value) SELECT i, 602-i FROM n;
                CREATE VIEW number_view AS SELECT value FROM numbers;
                """;
            command.ExecuteNonQuery();
        }
        var hash = Hash(_databasePath);
        var sort = new DatabaseTableSort(1, descending);
        var actual = new System.Collections.Generic.List<int>();
        for (var offset = 0; offset < 601; offset += 200)
        {
            var page = await _service.ReadPageAsync(_databasePath, "numbers", offset, 200, sort);
            Assert.Equal(offset, page.Offset);
            Assert.Equal(offset < 600, page.HasMore);
            actual.AddRange(page.Rows.Select(row => int.Parse(row[1])));
        }
        var expected = descending ? Enumerable.Range(1, 601).Reverse() : Enumerable.Range(1, 601);
        Assert.Equal(expected, actual);
        var view = await _service.ReadPageAsync(_databasePath, "number_view", 200, 200, new DatabaseTableSort(0, descending));
        Assert.Equal(expected.Skip(200).Take(200).Select(value => value.ToString()), view.Rows.Select(row => row[0]));
        Assert.Equal(hash, Hash(_databasePath));
    }

    [Fact]
    public async Task SortsNullsAndUnusualColumnNamesUsingSqliteSemantics()
    {
        using (var connection = new SqliteConnection($"Data Source={_databasePath};Pooling=False"))
        {
            connection.Open();
            using var command = connection.CreateCommand();
            command.CommandText = """"
                CREATE TABLE "odd table" ("odd ""column""; DROP TABLE people; --" TEXT);
                INSERT INTO "odd table" VALUES ('z'), (NULL), ('a');
                """";
            command.ExecuteNonQuery();
        }
        var ascending = await _service.ReadPageAsync(_databasePath, "odd table", 0, 10, new DatabaseTableSort(0));
        var descending = await _service.ReadPageAsync(_databasePath, "odd table", 0, 10, new DatabaseTableSort(0, true));

        Assert.Equal(new[] {"NULL", "a", "z"}, ascending.Rows.Select(row => row[0]));
        Assert.Equal(new[] {"z", "a", "NULL"}, descending.Rows.Select(row => row[0]));
        Assert.Equal(6, (await _service.ReadPageAsync(_databasePath, "people", 0, 10)).Rows.Count);
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(5)]
    [InlineData(int.MaxValue)]
    public async Task RejectsSortColumnsOutsideTheResultSchema(int index)
    {
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() =>
            _service.ReadPageAsync(_databasePath, "people", 0, 10, new DatabaseTableSort(index)));
    }

    [Fact]
    public async Task ReadPageReadsViewsAndQuotesUnusualNames()
    {
        var view = await _service.ReadPageAsync(_databasePath, "adults", 0, 100);
        var weird = await _service.ReadPageAsync(_databasePath, WeirdTable, 0, 100);

        Assert.Equal(5, view.Rows.Count);
        Assert.Equal("safe", Assert.Single(weird.Rows)[0]);
        Assert.Equal(6, (await _service.ReadPageAsync(_databasePath, "people", 0, 100)).Rows.Count);
    }

    [Theory]
    [InlineData("missing")]
    [InlineData("people_name")]
    [InlineData("people_touch")]
    [InlineData("people; DROP TABLE people")]
    [InlineData("PEOPLE")]
    public async Task ReadPageRejectsNamesThatAreNotExactTablesOrViews(string name)
    {
        await Assert.ThrowsAsync<InvalidOperationException>(() => _service.ReadPageAsync(_databasePath, name, 0, 10));

        Assert.Equal(6, (await _service.ReadPageAsync(_databasePath, "people", 0, 100)).Rows.Count);
    }

    [Fact]
    public async Task ReadingNeverModifiesTheDatabaseFile()
    {
        var hash = Hash(_databasePath);
        var written = File.GetLastWriteTimeUtc(_databasePath);
        var filesBefore = Directory.GetFiles(_directory).Length;

        await _service.ListObjectsAsync(_databasePath);
        await _service.ReadPageAsync(_databasePath, "people", 0, 100);
        await _service.ReadPageAsync(_databasePath, "adults", 0, 100);
        await _service.ReadPageAsync(_databasePath, "people", 0, 100, new DatabaseTableSort(1, true));
        await _service.SearchContentAsync(_databasePath, "Ann", false);

        Assert.Equal(hash, Hash(_databasePath));
        Assert.Equal(written, File.GetLastWriteTimeUtc(_databasePath));
        Assert.Equal(filesBefore, Directory.GetFiles(_directory).Length);
        File.Delete(_databasePath);
    }

    [Fact]
    public async Task InvalidInputsFail()
    {
        var text = Path.Combine(_directory, "text.db");
        File.WriteAllText(text, "this is not a SQLite database, but it is long enough to have a header");

        await Assert.ThrowsAsync<SqliteException>(() => _service.ListObjectsAsync(text));
        await Assert.ThrowsAsync<FileNotFoundException>(() =>
            _service.ListObjectsAsync(Path.Combine(_directory, "missing.db")));
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() =>
            _service.ReadPageAsync(_databasePath, "people", -1, 10));
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() =>
            _service.ReadPageAsync(_databasePath, "people", 0, 0));
        await Assert.ThrowsAsync<ArgumentException>(() => _service.ReadPageAsync(_databasePath, "", 0, 10));
    }

    [Fact]
    public async Task CancelledReadsThrowOperationCanceled()
    {
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            _service.ListObjectsAsync(_databasePath, cancellation.Token));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            _service.ReadPageAsync(_databasePath, "people", 0, 10, cancellation.Token));
    }

    private static string Hash(string path) => Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(path)));
}
