using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Data.Sqlite;
using RikerCommander.Services.Abstractions.AdvancedSearch;
using RikerCommander.Services.Archives.AdvancedSearch;
using Xunit;

namespace RikerCommander.Services.Databases.Tests;

public sealed class SqliteContentSearchTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory("riker-sqlite-search-").FullName;
    private readonly SqliteDatabaseService _database = new();
    private string DatabasePath => Path.Combine(_root, "sample.db");

    public SqliteContentSearchTests()
    {
        ExecuteSql("""
            CREATE TABLE people(id INTEGER PRIMARY KEY, name TEXT, note TEXT, photo BLOB);
            INSERT INTO people(name, note) VALUES ('Ann', 'A Needle in a haystack'), ('Bob', 'another Needle');
            CREATE TABLE orders(note TEXT);
            INSERT INTO orders VALUES ('Needle order');
            CREATE VIEW view_only AS SELECT 'view-only-token' AS note;
            CREATE TABLE schema_only_token(value TEXT);
            CREATE TABLE no_values(value TEXT, photo BLOB);
            INSERT INTO no_values VALUES (NULL, x'626C6F622D6F6E6C792D746F6B656E');
            """);
    }

    public void Dispose() => Directory.Delete(_root, true);

    private void ExecuteSql(string sql, params (string Name, object Value)[] parameters)
    {
        using var connection = new SqliteConnection(new SqliteConnectionStringBuilder
        {
            DataSource = DatabasePath, Pooling = false
        }.ToString());
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = sql;
        foreach (var (name, value) in parameters)
        {
            command.Parameters.AddWithValue(name, value);
        }
        command.ExecuteNonQuery();
    }

    private async Task<(List<AdvancedSearchResult> Results, AdvancedSearchSummary Summary)> SearchAsync(
        AdvancedSearchCriteria criteria)
    {
        var results = new List<AdvancedSearchResult>();
        var summary = await new AdvancedSearchService(_database).SearchAsync(criteria, results.Add);
        return (results, summary);
    }

    [Fact]
    public async Task FindsOneHitPerTableWithColumnPreviewAndDefinition()
    {
        var result = await _database.SearchContentAsync(DatabasePath, "needle", false);

        Assert.Empty(result.Issues);
        Assert.Equal(new[] {"orders", "people"}, result.Matches.Select(m => m.Table.Name));
        var people = Assert.Single(result.Matches, m => m.Table.Name == "people");
        Assert.Equal("note", people.ColumnName);
        Assert.Equal("A Needle in a haystack", people.Preview);
        Assert.StartsWith("CREATE TABLE people", people.Table.Sql);
    }

    [Theory]
    [InlineData("needle", true, 0)]
    [InlineData("Needle", true, 2)]
    [InlineData("NEEDLE", false, 2)]
    [InlineData("2", true, 1)]
    public async Task HonoursMatchCaseAndIncludesNumericValues(string text, bool matchCase, int count)
    {
        var result = await _database.SearchContentAsync(DatabasePath, text, matchCase);

        Assert.Equal(count, result.Matches.Count);
        Assert.Empty(result.Issues);
    }

    [Theory]
    [InlineData("NULL")]
    [InlineData("blob-only-token")]
    [InlineData("view-only-token")]
    [InlineData("schema_only_token")]
    public async Task DoesNotMatchNullsBlobsViewsOrSchemaText(string text)
    {
        var result = await _database.SearchContentAsync(DatabasePath, text, false);

        Assert.Empty(result.Matches);
        Assert.Empty(result.Issues);
    }

    [Fact]
    public async Task SearchesLongValuesAndUnicodeWithoutDisplayTruncationOrWildcardInterpretation()
    {
        const string text = "K\u016e\u0147 %_' OR 1=1; --";
        ExecuteSql("INSERT INTO people(name, note) VALUES ('long', $note)",
            ("$note", new string('x', 5000) + "\n" + text + new string('y', 500)));

        var result = await _database.SearchContentAsync(DatabasePath, text.ToLowerInvariant(), false);
        var hit = Assert.Single(result.Matches);
        Assert.Equal("people", hit.Table.Name);
        Assert.Contains(text, hit.Preview);
        Assert.StartsWith("...", hit.Preview);
        Assert.EndsWith("...", hit.Preview);
        Assert.DoesNotContain('\n', hit.Preview);
        Assert.InRange(hit.Preview.Length, text.Length, text.Length + 106);
        Assert.Empty((await _database.SearchContentAsync(DatabasePath, "not-there%' OR 1=1; --", false)).Matches);
    }

    [Fact]
    public async Task QuotesUnusualTableAndColumnNames()
    {
        ExecuteSql(""""
            CREATE TABLE "odd ""table""; DROP TABLE people; --" ("odd ""column""" TEXT);
            INSERT INTO "odd ""table""; DROP TABLE people; --" VALUES ('quoted-token');
            """");

        var result = await _database.SearchContentAsync(DatabasePath, "quoted-token", false);

        var hit = Assert.Single(result.Matches);
        Assert.Equal("odd \"table\"; DROP TABLE people; --", hit.Table.Name);
        Assert.Equal("odd \"column\"", hit.ColumnName);
        Assert.Equal(2, (await _database.ReadPageAsync(DatabasePath, "people", 0, 100)).Rows.Count);
    }

    [Fact]
    public async Task SearchesFtsTablesButNotTheirShadowTables()
    {
        ExecuteSql("CREATE VIRTUAL TABLE documents USING fts5(body); INSERT INTO documents VALUES ('fts-token');");

        var result = await _database.SearchContentAsync(DatabasePath, "fts-token", false);

        Assert.Equal("documents", Assert.Single(result.Matches).Table.Name);
        Assert.Empty(result.Issues);
    }

    [Fact]
    public async Task UnreadableTableIsReportedAndOtherTablesStillMatch()
    {
        ExecuteSql("CREATE VIRTUAL TABLE broken USING fts5(body, content='missing_source');");

        var result = await _database.SearchContentAsync(DatabasePath, "needle", false);

        Assert.Equal(new[] {"orders", "people"}, result.Matches.Select(m => m.Table.Name));
        var issue = Assert.Single(result.Issues);
        Assert.Equal("broken", issue.TableName);
        Assert.Contains("missing_source", issue.Message);
    }

    [Fact]
    public async Task SearchCanBeLimitedAndInvalidInputsAreRejected()
    {
        var result = await _database.SearchContentAsync(DatabasePath, "needle", false, 1);
        Assert.Equal("orders", Assert.Single(result.Matches).Table.Name);
        await Assert.ThrowsAsync<ArgumentException>(() => _database.SearchContentAsync(DatabasePath, "", false));
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() =>
            _database.SearchContentAsync(DatabasePath, "needle", false, 0));
    }

    [Fact]
    public async Task CancellationInterruptsContentSearch()
    {
        ExecuteSql("""
            CREATE TABLE many_rows(id INTEGER, value TEXT GENERATED ALWAYS AS (hex(zeroblob(4096))) VIRTUAL);
            WITH RECURSIVE n(i) AS (SELECT 1 UNION ALL SELECT i+1 FROM n WHERE i < 100000)
            INSERT INTO many_rows(id) SELECT i FROM n;
            """);
        using var cancellation = new CancellationTokenSource(TimeSpan.FromMilliseconds(50));

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            _database.SearchContentAsync(DatabasePath, "never-present", false, cancellationToken: cancellation.Token)
                .WaitAsync(TimeSpan.FromSeconds(10)));
    }

    [Fact]
    public async Task AdvancedSearchEmitsRealDatabasePathsAndTableMetadataAlongsideTextFiles()
    {
        File.WriteAllText(Path.Combine(_root, "readme.txt"), "plain Needle");
        var (results, summary) = await SearchAsync(new AdvancedSearchCriteria
        {
            RootDirectory = _root, ContentText = "needle", SearchSqliteDatabases = true
        });

        Assert.True(summary.IsComplete, string.Join("; ", summary.Issues));
        Assert.Equal(3, results.Count);
        var tables = results.Where(r => r.DatabaseTable != null).ToArray();
        Assert.Equal(new[] {"orders", "people"}, tables.Select(r => r.DatabaseTable.Name));
        Assert.All(tables, result =>
        {
            Assert.Equal(DatabasePath, result.FullPath);
            Assert.Equal(DatabasePath, result.LocalPath);
            Assert.Equal("sample.db", result.Name);
            Assert.Equal(_root, result.ContainerPath);
            Assert.StartsWith("note:", result.MatchSummary);
            Assert.False(result.IsArchiveEntry);
        });
        Assert.Single(results, r => r.Name == "readme.txt" && r.DatabaseTable == null);
    }

    [Fact]
    public async Task HeaderDetectionWorksWithoutSqliteExtensionAndFalseDbFilesRemainTextSearchable()
    {
        var renamed = Path.Combine(_root, "database.data");
        File.Move(DatabasePath, renamed);
        File.WriteAllText(Path.Combine(_root, "not-sqlite.db"), "plain needle");
        var (results, summary) = await SearchAsync(new AdvancedSearchCriteria
        {
            RootDirectory = _root, ContentText = "needle", SearchSqliteDatabases = true
        });

        Assert.True(summary.IsComplete);
        Assert.Equal(2, results.Count(r => r.FullPath == renamed && r.DatabaseTable != null));
        Assert.Single(results, r => r.Name == "not-sqlite.db" && r.DatabaseTable == null);
    }

    [Fact]
    public async Task DisabledOptionAndEmptyContentDoNotProduceTableHits()
    {
        var disabled = await SearchAsync(new AdvancedSearchCriteria {RootDirectory = _root, ContentText = "needle"});
        Assert.All(disabled.Results, result => Assert.Null(result.DatabaseTable));

        var namesOnly = await SearchAsync(new AdvancedSearchCriteria
        {
            RootDirectory = _root, SearchSqliteDatabases = true
        });
        Assert.Equal(DatabasePath, Assert.Single(namesOnly.Results).FullPath);
        Assert.Null(namesOnly.Results[0].DatabaseTable);
    }

    [Theory]
    [InlineData("name")]
    [InlineData("size")]
    [InlineData("date")]
    [InlineData("attributes")]
    public async Task DatabaseFileFiltersAreAppliedBeforeTableSearch(string filter)
    {
        var (results, summary) = await SearchAsync(new AdvancedSearchCriteria
        {
            RootDirectory = _root, ContentText = "needle", SearchSqliteDatabases = true,
            NameMasks = filter == "name" ? "*.txt" : "",
            MaxSizeBytes = filter == "size" ? 1 : null,
            DateFrom = filter == "date" ? DateTime.Now.AddDays(1) : null,
            RequiredAttributes = filter == "attributes" ? FileAttributes.Hidden : 0
        });

        Assert.Empty(results);
        Assert.True(summary.IsComplete);
    }

    [Fact]
    public async Task DatabaseSizeAndResultLimitsAreReported()
    {
        var limitedSize = await SearchAsync(new AdvancedSearchCriteria
        {
            RootDirectory = _root, ContentText = "needle", SearchSqliteDatabases = true,
            MaxContentBytesPerFile = 100
        });
        Assert.Empty(limitedSize.Results);
        Assert.Contains(limitedSize.Summary.Issues, i => i.Path == DatabasePath && i.Message.Contains("100 byte limit"));
        Assert.False(limitedSize.Summary.IsComplete);

        var limitedResults = await SearchAsync(new AdvancedSearchCriteria
        {
            RootDirectory = _root, ContentText = "needle", SearchSqliteDatabases = true, MaxResults = 1
        });
        Assert.Single(limitedResults.Results);
        Assert.True(limitedResults.Summary.ResultLimitReached);
        Assert.False(limitedResults.Summary.IsComplete);
    }

    [Fact]
    public async Task ExactResultLimitDoesNotReportIncompleteSearchWithoutAnotherHit()
    {
        var (results, summary) = await SearchAsync(new AdvancedSearchCriteria
        {
            RootDirectory = _root, ContentText = "haystack", SearchSqliteDatabases = true, MaxResults = 1
        });

        Assert.Equal("people", Assert.Single(results).DatabaseTable.Name);
        Assert.False(summary.ResultLimitReached);
        Assert.True(summary.IsComplete);
    }

    [Fact]
    public async Task SqliteAndArchiveContentSearchWorkTogether()
    {
        var archive = Path.Combine(_root, "pack.zip");
        using (var zip = System.IO.Compression.ZipFile.Open(archive, System.IO.Compression.ZipArchiveMode.Create))
        using (var writer = new StreamWriter(zip.CreateEntry("inside.txt").Open()))
        {
            writer.Write("archive needle");
        }

        var (results, summary) = await SearchAsync(new AdvancedSearchCriteria
        {
            RootDirectory = _root, ContentText = "needle", SearchSqliteDatabases = true, SearchArchives = true
        });

        Assert.True(summary.IsComplete, string.Join("; ", summary.Issues));
        Assert.Equal(2, results.Count(r => r.DatabaseTable != null));
        Assert.Equal("inside.txt", Assert.Single(results, r => r.IsArchiveEntry).ArchiveEntryPath);
        Assert.Equal(1, summary.ArchivesSearched);
    }

    [Fact]
    public async Task CorruptDatabaseAndTableErrorsDoNotAbortOtherFileSearches()
    {
        var broken = Path.Combine(_root, "broken.db");
        File.WriteAllBytes(broken, System.Text.Encoding.ASCII.GetBytes("SQLite format 3\0" + new string('x', 200)));
        ExecuteSql("CREATE VIRTUAL TABLE broken USING fts5(body, content='missing_source');");
        File.WriteAllText(Path.Combine(_root, "good.txt"), "needle");

        var (results, summary) = await SearchAsync(new AdvancedSearchCriteria
        {
            RootDirectory = _root, ContentText = "needle", SearchSqliteDatabases = true
        });

        Assert.Equal(3, results.Count);
        Assert.Contains(results, r => r.Name == "good.txt");
        Assert.Contains(summary.Issues, i => i.Path == broken && i.Severity == AdvancedSearchIssueSeverity.Error);
        Assert.Contains(summary.Issues, i => i.Path == DatabasePath && i.Message.Contains("SQLite table 'broken'"));
        Assert.False(summary.IsComplete);
    }
}
