using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Moq;
using RikerCommander.Services.Abstractions.AdvancedSearch;
using RikerCommander.Services.Abstractions.Archive;
using RikerCommander.Services.Abstractions.Databases;
using RikerCommander.Services.Abstractions.Models.Enums;
using RikerCommander.Services.Archives.AdvancedSearch;
using Xunit;

namespace RikerCommander.Services.Archives.Tests;

public class AdvancedSearchServiceTests : IDisposable
{
    private readonly string _root = Path.Combine(Directory.GetCurrentDirectory(), "AdvSearch-" + Guid.NewGuid().ToString("N"));
    private readonly AdvancedSearchService _service = new(Mock.Of<ISqliteDatabaseService>());

    public AdvancedSearchServiceTests() => Directory.CreateDirectory(_root);

    public void Dispose()
    {
        try
        {
            foreach (var file in Directory.EnumerateFiles(_root, "*", SearchOption.AllDirectories))
            {
                File.SetAttributes(file, FileAttributes.Normal);
            }

            Directory.Delete(_root, true);
        }
        catch (IOException)
        {
        }
    }

    private async Task<(List<AdvancedSearchResult> Results, AdvancedSearchSummary Summary)> RunAsync(
        AdvancedSearchCriteria criteria, CancellationToken token = default)
    {
        var results = new List<AdvancedSearchResult>();
        var summary = await _service.SearchAsync(criteria, results.Add, null, token);
        return (results, summary);
    }

    private AdvancedSearchCriteria Criteria(string masks = "", string text = "", bool archives = false) => new()
    {
        RootDirectory = _root,
        NameMasks = masks,
        ContentText = text,
        SearchArchives = archives
    };

    private string Write(string relative, string text, Encoding encoding = null)
    {
        var path = Path.Combine(_root, relative);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, text, encoding ?? new UTF8Encoding(false));
        return path;
    }

    [Fact]
    public async Task ContentMatchSpanningReadBufferBoundaryIsFound()
    {
        // The needle starts 3 characters before the 64 KiB read boundary and ends after it.
        Write("big.txt", new string('a', 64 * 1024 - 3) + "BoundaryNeedle" + new string('b', 100));
        Write("none.txt", new string('a', 64 * 1024 + 200));

        var (results, summary) = await RunAsync(Criteria(text: "boundaryneedle"));

        var hit = Assert.Single(results);
        Assert.Equal("big.txt", hit.Name);
        Assert.StartsWith("line 1:", hit.MatchSummary);
        Assert.True(summary.IsComplete);
    }

    [Fact]
    public async Task ContentSearchHonoursCaseAndReportsLineNumber()
    {
        Write("a.txt", "one\ntwo\nthree Needle here\n");

        var insensitive = await RunAsync(Criteria(text: "NEEDLE"));
        var sensitive = await RunAsync(new AdvancedSearchCriteria
        {
            RootDirectory = _root, ContentText = "NEEDLE", ContentCaseSensitive = true
        });

        Assert.Contains("line 3:", Assert.Single(insensitive.Results).MatchSummary);
        Assert.Empty(sensitive.Results);
    }

    [Theory]
    [InlineData("utf8bom")]
    [InlineData("utf16le")]
    [InlineData("utf16be")]
    [InlineData("utf32")]
    [InlineData("utf16le-nobom")]
    public async Task ContentSearchDecodesUnicodeEncodings(string kind)
    {
        const string text = "prefix žluťoučký kůň suffix";
        byte[] bytes = kind switch
        {
            "utf8bom" => new UTF8Encoding(true).GetPreamble().Concat(Encoding.UTF8.GetBytes(text)).ToArray(),
            "utf16le" => new UnicodeEncoding(false, true).GetPreamble().Concat(Encoding.Unicode.GetBytes(text)).ToArray(),
            "utf16be" => new UnicodeEncoding(true, true).GetPreamble().Concat(Encoding.BigEndianUnicode.GetBytes(text)).ToArray(),
            "utf32" => new UTF32Encoding(false, true).GetPreamble().Concat(Encoding.UTF32.GetBytes(text)).ToArray(),
            _ => Encoding.Unicode.GetBytes("ascii only needle text here")
        };
        File.WriteAllBytes(Path.Combine(_root, "enc.txt"), bytes);
        var pattern = kind == "utf16le-nobom" ? "needle" : "KŮŇ";

        var (results, _) = await RunAsync(Criteria(text: pattern));

        Assert.Single(results);
    }

    public static IEnumerable<object[]> SearchableLegacyEncodings()
    {
        yield return new object[] {AdvancedSearchTextEncoding.Ascii, 20127, "searchable"};
        yield return new object[] {AdvancedSearchTextEncoding.Windows874, 874, "ภาษาไทย"};
        yield return new object[] {AdvancedSearchTextEncoding.Windows1250, 1250, "žluťoučký"};
        yield return new object[] {AdvancedSearchTextEncoding.Windows1251, 1251, "Привет"};
        yield return new object[] {AdvancedSearchTextEncoding.Windows1252, 1252, "café"};
        yield return new object[] {AdvancedSearchTextEncoding.Windows1253, 1253, "γειά"};
        yield return new object[] {AdvancedSearchTextEncoding.Windows1254, 1254, "Türkçe"};
        yield return new object[] {AdvancedSearchTextEncoding.Windows1255, 1255, "שלום"};
        yield return new object[] {AdvancedSearchTextEncoding.Windows1256, 1256, "مرحبا"};
        yield return new object[] {AdvancedSearchTextEncoding.Windows1257, 1257, "Latvija"};
        yield return new object[] {AdvancedSearchTextEncoding.Windows1258, 1258, "Xin chao"};
        yield return new object[] {AdvancedSearchTextEncoding.Dos437, 437, "searchable"};
        yield return new object[] {AdvancedSearchTextEncoding.Dos850, 850, "café"};
        yield return new object[] {AdvancedSearchTextEncoding.Dos852, 852, "žluť"};
        yield return new object[] {AdvancedSearchTextEncoding.Dos866, 866, "Привет"};
        yield return new object[] {AdvancedSearchTextEncoding.Iso8859_2, 28592, "žluť"};
        yield return new object[] {AdvancedSearchTextEncoding.Iso8859_5, 28595, "Привет"};
        yield return new object[] {AdvancedSearchTextEncoding.Iso8859_7, 28597, "γειά"};
        yield return new object[] {AdvancedSearchTextEncoding.Iso8859_9, 28599, "Türkçe"};
        yield return new object[] {AdvancedSearchTextEncoding.Iso8859_15, 28605, "café"};
        yield return new object[] {AdvancedSearchTextEncoding.Koi8R, 20866, "Привет"};
        yield return new object[] {AdvancedSearchTextEncoding.Koi8U, 21866, "Україна"};
        yield return new object[] {AdvancedSearchTextEncoding.ShiftJis, 932, "日本語"};
        yield return new object[] {AdvancedSearchTextEncoding.EucJp, 51932, "日本語"};
        yield return new object[] {AdvancedSearchTextEncoding.Gb2312, 936, "中文"};
        yield return new object[] {AdvancedSearchTextEncoding.Big5, 950, "中文"};
        yield return new object[] {AdvancedSearchTextEncoding.EucKr, 51949, "한국어"};
        yield return new object[] {AdvancedSearchTextEncoding.Dos737, 737, "α"};
        yield return new object[] {AdvancedSearchTextEncoding.Dos775, 775, "ā"};
        yield return new object[] {AdvancedSearchTextEncoding.Dos855, 855, "а"};
        yield return new object[] {AdvancedSearchTextEncoding.Dos857, 857, "ç"};
        yield return new object[] {AdvancedSearchTextEncoding.Dos858, 858, "€"};
        yield return new object[] {AdvancedSearchTextEncoding.Dos860, 860, "ã"};
        yield return new object[] {AdvancedSearchTextEncoding.Dos861, 861, "ð"};
        yield return new object[] {AdvancedSearchTextEncoding.Dos863, 863, "é"};
        yield return new object[] {AdvancedSearchTextEncoding.Dos865, 865, "æ"};
        yield return new object[] {AdvancedSearchTextEncoding.Dos869, 869, "α"};
        yield return new object[] {AdvancedSearchTextEncoding.Iso8859_3, 28593, "Ħ"};
        yield return new object[] {AdvancedSearchTextEncoding.Iso8859_4, 28594, "Ā"};
        yield return new object[] {AdvancedSearchTextEncoding.Iso8859_6, 28596, "مرحبا"};
        yield return new object[] {AdvancedSearchTextEncoding.Iso8859_8, 28598, "שלום"};
        yield return new object[] {AdvancedSearchTextEncoding.Iso8859_13, 28603, "Ą"};
    }

    [Theory]
    [MemberData(nameof(SearchableLegacyEncodings))]
    public async Task ContentSearchSupportsExplicitLegacyEncoding(
        AdvancedSearchTextEncoding textEncoding, int codePage, string content)
    {
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
        var bytes = Encoding.GetEncoding(codePage).GetBytes(content);
        File.WriteAllBytes(Path.Combine(_root, "legacy.txt"), bytes);
        var criteria = new AdvancedSearchCriteria
        {
            RootDirectory = _root,
            ContentText = content,
            ContentEncoding = textEncoding
        };

        var (results, _) = await RunAsync(criteria);

        Assert.Equal("legacy.txt", Assert.Single(results).Name);
    }

    [Fact]
    public async Task NameMasksSupportIncludeExcludeAndQuestionMark()
    {
        Write("a1.txt", "x");
        Write("a2.txt", "x");
        Write("a10.txt", "x");
        Write("b.log", "x");
        Write(Path.Combine("sub", "c.txt"), "x");

        var (results, _) = await RunAsync(Criteria("a?.txt;*.log|a2.*"));

        Assert.Equal(new[] {"a1.txt", "b.log"}, results.Select(r => r.Name).OrderBy(n => n));
    }

    [Fact]
    public async Task NonRecursiveSearchStaysInRoot()
    {
        Write("top.txt", "x");
        Write(Path.Combine("sub", "deep.txt"), "x");
        var criteria = new AdvancedSearchCriteria {RootDirectory = _root, IncludeSubdirectories = false};

        var (results, _) = await RunAsync(criteria);

        Assert.Equal("top.txt", Assert.Single(results).Name);
    }

    [Fact]
    public async Task SizeFilterUsesExactInclusiveBytes()
    {
        File.WriteAllBytes(Path.Combine(_root, "s9"), new byte[9]);
        File.WriteAllBytes(Path.Combine(_root, "s10"), new byte[10]);
        File.WriteAllBytes(Path.Combine(_root, "s11"), new byte[11]);
        File.WriteAllBytes(Path.Combine(_root, "s12"), new byte[12]);

        var (results, _) = await RunAsync(new AdvancedSearchCriteria
        {
            RootDirectory = _root, MinSizeBytes = 10, MaxSizeBytes = 11
        });

        Assert.Equal(new[] {"s10", "s11"}, results.Select(r => r.Name).OrderBy(n => n));
        Assert.All(results, r => Assert.Equal(r.Name == "s10" ? 10 : 11, r.Size));
    }

    [Fact]
    public async Task DateFilterIsInclusiveAndSelectable()
    {
        var old = Write("old.txt", "x");
        var edge = Write("edge.txt", "x");
        var recent = Write("recent.txt", "x");
        var stamp = new DateTime(2024, 5, 1, 12, 0, 0, DateTimeKind.Local);
        File.SetLastWriteTime(old, stamp.AddSeconds(-1));
        File.SetLastWriteTime(edge, stamp);
        File.SetLastWriteTime(recent, stamp.AddDays(5));

        var (results, _) = await RunAsync(new AdvancedSearchCriteria
        {
            RootDirectory = _root, DateFrom = stamp, DateTo = stamp.AddDays(5)
        });

        Assert.Equal(new[] {"edge.txt", "recent.txt"}, results.Select(r => r.Name).OrderBy(n => n));
    }

    [Fact]
    public async Task AttributeFilterRequiresAndExcludes()
    {
        var locked = Write("ro.txt", "x");
        Write("rw.txt", "x");
        File.SetAttributes(locked, FileAttributes.ReadOnly);

        var required = await RunAsync(new AdvancedSearchCriteria
        {
            RootDirectory = _root, RequiredAttributes = FileAttributes.ReadOnly
        });
        var excluded = await RunAsync(new AdvancedSearchCriteria
        {
            RootDirectory = _root, ExcludedAttributes = FileAttributes.ReadOnly
        });

        Assert.Equal("ro.txt", Assert.Single(required.Results).Name);
        Assert.Equal("rw.txt", Assert.Single(excluded.Results).Name);
    }

    [Fact]
    public async Task ResultLimitIsReportedExplicitly()
    {
        for (var i = 0; i < 5; i++)
        {
            Write($"f{i}.txt", "x");
        }

        var (results, summary) = await RunAsync(new AdvancedSearchCriteria {RootDirectory = _root, MaxResults = 2});

        Assert.Equal(2, results.Count);
        Assert.True(summary.ResultLimitReached);
        Assert.False(summary.IsComplete);
        Assert.Contains(summary.Issues, i => i.Message.Contains("Stopped after 2"));
    }

    [Fact]
    public async Task CancellationReturnsCancelledSummary()
    {
        Write("a.txt", "x");
        using var cts = new CancellationTokenSource();
        cts.Cancel();

        var (_, summary) = await RunAsync(Criteria(), cts.Token);

        Assert.True(summary.WasCancelled);
        Assert.False(summary.IsComplete);
    }

    [Fact]
    public async Task UnreadableFileIsReportedNotSilentlyDropped()
    {
        var path = Write("locked.txt", "needle");
        using var exclusive = new FileStream(path, FileMode.Open, FileAccess.ReadWrite, FileShare.None);

        var (results, summary) = await RunAsync(Criteria(text: "needle"));

        Assert.Empty(results);
        Assert.Contains(summary.Issues, i => i.Severity == AdvancedSearchIssueSeverity.Error && i.Path == path);
    }

    [Fact]
    public async Task TruncatedContentScanIsReported()
    {
        Write("long.txt", new string('a', 5000) + "needle");

        var (results, summary) = await RunAsync(new AdvancedSearchCriteria
        {
            RootDirectory = _root, ContentText = "needle", MaxContentBytesPerFile = 1000
        });

        Assert.Empty(results);
        Assert.Contains(summary.Issues, i => i.Message.Contains("first 1000 bytes"));
    }

    [Fact]
    public async Task DirectoryLinksAreNotTraversed()
    {
        var target = Path.Combine(_root, "target");
        Write(Path.Combine("target", "inside.txt"), "needle");
        var link = Path.Combine(_root, "link");
        try
        {
            Directory.CreateSymbolicLink(link, target);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return; // Symbolic links require privileges on this machine.
        }

        var (results, summary) = await RunAsync(Criteria(text: "needle"));

        Assert.Single(results);
        Assert.Equal(1, summary.ReparsePointsSkipped);
    }

    [Fact]
    public async Task ZipEntriesAreSearchedInPlaceWithoutExtraction()
    {
        var zipPath = Path.Combine(_root, "pack.zip");
        using (var zip = ZipFile.Open(zipPath, ZipArchiveMode.Create))
        {
            WriteEntry(zip, "docs/readme.txt", "hello ZipNeedle world");
            WriteEntry(zip, "docs/other.txt", "nothing");
            WriteEntry(zip, "inner.zip", "not really a zip");
        }

        var before = Directory.GetFileSystemEntries(_root, "*", SearchOption.AllDirectories).Length;
        var (results, summary) = await RunAsync(Criteria(text: "zipneedle", archives: true));
        var after = Directory.GetFileSystemEntries(_root, "*", SearchOption.AllDirectories).Length;

        var hit = Assert.Single(results);
        Assert.True(hit.IsArchiveEntry);
        Assert.Equal("docs/readme.txt", hit.ArchiveEntryPath);
        Assert.Equal(zipPath + "!/docs/readme.txt", hit.FullPath);
        Assert.Equal(zipPath, hit.ContainerPath);
        Assert.Equal(zipPath, hit.LocalPath);
        Assert.Null(hit.Attributes);
        Assert.Equal(before, after);
        Assert.Equal(1, summary.ArchivesSearched);
        Assert.Equal(1, summary.NestedArchivesNotSearched);
    }

    [Fact]
    public async Task ArchiveSearchUsesTheConfiguredArchiveTypeMapper()
    {
        var archivePath = Path.Combine(_root, "custom.container");
        using (var archive = ZipFile.Open(archivePath, ZipArchiveMode.Create))
        {
            WriteEntry(archive, "mapped.txt", "configured archive needle");
        }

        var archiveTypeMapper = new Mock<IArchiveTypeMapper>();
        archiveTypeMapper.Setup(mapper => mapper.GetArchiveTypeFrom(archivePath)).Returns(ArchiveType.Zip);
        var service = new AdvancedSearchService(Mock.Of<ISqliteDatabaseService>(), archiveTypeMapper.Object);
        var results = new List<AdvancedSearchResult>();
        var summary = await service.SearchAsync(Criteria(text: "configured archive needle", archives: true), results.Add);

        var hit = Assert.Single(results);
        Assert.Equal("mapped.txt", hit.Name);
        Assert.True(hit.IsArchiveEntry);
        Assert.Equal(1, summary.ArchivesSearched);
        archiveTypeMapper.Verify(mapper => mapper.GetArchiveTypeFrom(archivePath), Times.Once);
    }

    [Fact]
    public async Task ArchiveContentSearchSupportsExplicitWindows1252Encoding()
    {
        var zipPath = Path.Combine(_root, "legacy.zip");
        using (var zip = ZipFile.Open(zipPath, ZipArchiveMode.Create))
        {
            var entry = zip.CreateEntry("legacy.txt");
            using var stream = entry.Open();
            stream.Write(new byte[] {99, 97, 102, 0xe9});
        }

        var criteria = new AdvancedSearchCriteria
        {
            RootDirectory = _root,
            ContentText = "café",
            ContentEncoding = AdvancedSearchTextEncoding.Windows1252,
            SearchArchives = true
        };

        var (results, _) = await RunAsync(criteria);

        var hit = Assert.Single(results);
        Assert.True(hit.IsArchiveEntry);
        Assert.Equal("legacy.txt", hit.Name);
    }

    [Fact]
    public async Task ArchiveEntrySizeLimitIsReportedAndAttributeFilterSkipsArchives()
    {
        var zipPath = Path.Combine(_root, "pack.zip");
        using (var zip = ZipFile.Open(zipPath, ZipArchiveMode.Create))
        {
            WriteEntry(zip, "big.txt", new string('x', 4000) + "needle");
        }

        var limited = await RunAsync(new AdvancedSearchCriteria
        {
            RootDirectory = _root, ContentText = "needle", SearchArchives = true, MaxArchiveEntryBytes = 100
        });
        var withAttributes = await RunAsync(new AdvancedSearchCriteria
        {
            RootDirectory = _root, ContentText = "needle", SearchArchives = true,
            ExcludedAttributes = FileAttributes.Hidden
        });

        Assert.Empty(limited.Results);
        Assert.Contains(limited.Summary.Issues, i => i.Message.Contains("exceeds the 100 byte limit"));
        Assert.Equal(0, withAttributes.Summary.ArchivesSearched);
        Assert.Contains(withAttributes.Summary.Issues, i => i.Message.Contains("Attribute filters"));
    }

    [Fact]
    public async Task ArchiveEntryNameDateAndSizeFiltersApply()
    {
        var zipPath = Path.Combine(_root, "pack.zip");
        using (var zip = ZipFile.Open(zipPath, ZipArchiveMode.Create))
        {
            var a = zip.CreateEntry("a.txt");
            a.LastWriteTime = new DateTimeOffset(2020, 1, 1, 0, 0, 0, TimeSpan.Zero);
            using (var w = new StreamWriter(a.Open())) w.Write("12345");
            var b = zip.CreateEntry("b.txt");
            b.LastWriteTime = new DateTimeOffset(2025, 1, 1, 0, 0, 0, TimeSpan.Zero);
            using (var w = new StreamWriter(b.Open())) w.Write("12345");
        }

        var (results, _) = await RunAsync(new AdvancedSearchCriteria
        {
            RootDirectory = _root, NameMasks = "*.txt", SearchArchives = true, MinSizeBytes = 5, MaxSizeBytes = 5,
            DateFrom = new DateTime(2024, 1, 1)
        });

        var hit = Assert.Single(results, r => r.IsArchiveEntry);
        Assert.Equal("b.txt", hit.Name);
        Assert.Equal(5, hit.Size);
    }

    [Fact]
    public async Task ArchivePreviewCopiesOneEntryReadOnlyAndCleansUp()
    {
        var zipPath = Path.Combine(_root, "pack.zip");
        using (var zip = ZipFile.Open(zipPath, ZipArchiveMode.Create))
        {
            WriteEntry(zip, "../evil/..\\name.txt", "payload");
        }

        var preview = await _service.CreateArchiveEntryPreviewAsync(zipPath, "../evil/..\\name.txt", 1024);

        Assert.Equal("payload", File.ReadAllText(preview));
        Assert.True(new FileInfo(preview).IsReadOnly);
        Assert.StartsWith(Path.Combine(Path.GetTempPath(), "RikerCommanderSearchPreview"), preview);
        await Assert.ThrowsAsync<InvalidDataException>(() =>
            _service.CreateArchiveEntryPreviewAsync(zipPath, "../evil/..\\name.txt", 3));

        _service.DeletePreview(preview);
        Assert.False(File.Exists(preview));
    }

    [Fact]
    public async Task SevenZipEntriesAreSearchedInPlaceWithoutExtraction()
    {
        const string fixture = "N3q8ryccAATjJSEqgwAAAAAAAAAhAAAAAAAAABCl+xQBABZhcmNoaXZlIGJyb3dzZXIgZml4dHVyZQAAAIEzB64Pz7XvEA/r6py/Nj3+dICx5CP/OyrDakBNiVTWS/k3LjE0hWDmqTHvOkR+tPHdDlhWWFiqFJoThzlMzWdq12rB4zo7gSMKxb/EE0goQ04eFoP6OFyQNqBUNTTd+IwlBy12zhcGGwEJaAAHCwEAASMDAQEFXQAQAAAMgIYKAZbmQeYAAA==";
        var archivePath = Path.Combine(_root, "sample.7z");
        File.WriteAllBytes(archivePath, Convert.FromBase64String(fixture));
        var before = Directory.GetFileSystemEntries(_root, "*", SearchOption.AllDirectories);

        var (results, summary) = await RunAsync(Criteria("child.*", "BROWSER fixture", archives: true));

        var hit = Assert.Single(results);
        Assert.Equal("folder/child.txt", hit.ArchiveEntryPath);
        Assert.Equal(archivePath + "!/folder/child.txt", hit.FullPath);
        Assert.Contains("line 1:", hit.MatchSummary);
        Assert.Equal(1, summary.ArchivesSearched);
        Assert.Equal(before, Directory.GetFileSystemEntries(_root, "*", SearchOption.AllDirectories));

        var preview = await _service.CreateArchiveEntryPreviewAsync(archivePath, hit.ArchiveEntryPath, 1024);
        Assert.Equal("archive browser fixture", File.ReadAllText(preview));
        _service.DeletePreview(preview);
    }

    // secret.txt ("hidden NEEDLE text") in 7z archives protected with the password "Riker", created by 7-Zip.
    private const string EncryptedHeaders7z =
        "N3q8ryccAARbvqDeoAAAAAAAAAAvAAAAAAAAAGdsiO3Jmt4t4/veSLDmSZX9dNa+hFIm66v1t8rAto/Nk8krWgFKpjCM+W4os792cM9E98C8+gZEUAbkWseJBBg7oG3lAMvkmO/2mtL/ZwcCTvHRphEdfW8J/EmRwc7yvkIK4Sts38ethN1bEQyLgkAKQL/hjQszWfyXm+MhgQeZ32aooCUVTHYgu554wMoI62pUR/u8CsvtACp5djeIk+jVX3c+FwYgAQmAgAAHCwEAASQG8QcBElMPShLGWJK6ni3psqPSHtdKDgxyCgEZSWcAAAA=";

    private const string EncryptedData7z =
        "N3q8ryccAATQy9/2IAAAAAAAAAByAAAAAAAAACp53VpYhH5kfLLrqRyG0DfJ3Uz0BRumARt8Osp723Uq8TxSewEEBgABCSAABwsBAAIkBvEHARJTDzrsFc94fkf5nOOwRFc2zx8hIQEAAQAMFhIACAoBT9D1hgAABQEZAQARFwBzAGUAYwByAGUAdAAuAHQAeAB0AAAAGQQAAAAAFAoBALeCZm6uiN0BFQYBACAAAAAAAA==";

    [Theory]
    [InlineData(EncryptedHeaders7z, "")]
    [InlineData(EncryptedHeaders7z, "needle")]
    [InlineData(EncryptedData7z, "")]
    [InlineData(EncryptedData7z, "needle")]
    public async Task PasswordProtected7zIsReportedAndDoesNotAbortTheSearch(string archive, string text)
    {
        File.WriteAllBytes(Path.Combine(_root, "locked.7z"), Convert.FromBase64String(archive));
        Write("z-after.txt", "plain needle");

        var (results, summary) = await RunAsync(Criteria(masks: "*.txt", text: text, archives: true));

        Assert.Contains(results, r => r.Name == "z-after.txt");
        Assert.DoesNotContain(results, r => r.ArchiveEntryPath != null && text.Length > 0);
        Assert.Contains(summary.Issues, i => i.Path.Contains("locked.7z") &&
                                             i.Severity != AdvancedSearchIssueSeverity.Info);
        Assert.False(summary.WasCancelled);
    }

    [Fact]
    public async Task InvalidCriteriaAreRejected()
    {
        await Assert.ThrowsAsync<ArgumentException>(() => _service.SearchAsync(
            new AdvancedSearchCriteria {RootDirectory = _root, MinSizeBytes = 5, MaxSizeBytes = 1}, _ => { }));
        await Assert.ThrowsAsync<ArgumentException>(() => _service.SearchAsync(
            new AdvancedSearchCriteria {RootDirectory = _root, NameMasks = "a|b|c"}, _ => { }));
    }

    private static void WriteEntry(ZipArchive zip, string name, string content)
    {
        using var writer = new StreamWriter(zip.CreateEntry(name).Open());
        writer.Write(content);
    }
}
