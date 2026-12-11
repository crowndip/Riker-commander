using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using RikerCommander.Services.Abstractions;
using RikerCommander.Services.Abstractions.Archive;
using RikerCommander.Services.Abstractions.Models.Enums;
using Moq;
using Moq.AutoMock;
using Xunit;

namespace RikerCommander.Services.Archives.Tests;

public class ArchiveTests : IDisposable
{
    private const string TestDirName = "Dir";
    private const string TestExtractDirName = "ExtractDir";
    private const string TestInnerDirName = "InnerDir";
    private const string TestInnerFileName = "InnerFile.txt";
    private const string TestInnerFileText = "TestInnerFileText";
    private const string TestInnerDirFileName = "InnerDirFile.txt";
    private const string TestInnerDirFileText = "TestInnerDirFileText";

    private readonly AutoMocker _autoMocker;
    private readonly string _testDirectory;
    private readonly string _testInnerDirectory;
    private readonly string _testInnerFile;
    private readonly string _testInnerDirectoryFile;
    private readonly string _testExtractDirectory;
    private readonly string _newInnerFile;
    private readonly string _newInnerDirFile;

    public ArchiveTests()
    {
        _autoMocker = new AutoMocker();
        _testDirectory = Path.Combine(Directory.GetCurrentDirectory(), TestDirName);
        _testInnerDirectory = Path.Combine(_testDirectory, TestInnerDirName);
        _testInnerFile = Path.Combine(_testDirectory, TestInnerFileName);
        _testInnerDirectoryFile = Path.Combine(_testInnerDirectory, TestInnerDirFileName);
        _testExtractDirectory = Path.Combine(_testInnerDirectory, TestExtractDirName);
        _newInnerFile = Path.Combine(_testExtractDirectory, TestInnerFileName);
        _newInnerDirFile = Path.Combine(_testExtractDirectory, TestInnerDirName, TestInnerDirFileName);

        CreateNodes();
        Setup();
    }

    [Theory]
    [InlineData("archive.tar", ArchiveType.Tar)]
    [InlineData("archive.zip", ArchiveType.Zip)]
    [InlineData("archive.tar.gz", ArchiveType.TarGz)]
    [InlineData("archive.tar.bz2", ArchiveType.TarBz2)]
    [InlineData("archive.tar.lz", ArchiveType.TarLz)]
    public async Task TestArchiveCreateExtractMultipleFiles(string outputFileName, ArchiveType archiveType)
    {
        var archivePath = Path.Combine(_testDirectory, outputFileName);

        var factory = _autoMocker.CreateInstance<ArchiveProcessorFactory>();
        var writer = factory.CreateWriter(archiveType);
        Assert.NotNull(writer);

        await writer.PackAsync(new[] {_testInnerFile}, new[] {_testInnerDirectory},
            _testDirectory, archivePath);

        var isArchiveExists = File.Exists(archivePath);
        Assert.True(isArchiveExists);

        var reader = factory.CreateReader(archiveType);
        Assert.NotNull(reader);

        await reader.ExtractAsync(archivePath, _testExtractDirectory);

        Assert.True(File.Exists(_newInnerFile));
        Assert.Equal(TestInnerFileText, await File.ReadAllTextAsync(_newInnerFile));

        Assert.True(File.Exists(_newInnerDirFile));
        Assert.Equal(TestInnerDirFileText, await File.ReadAllTextAsync(_newInnerDirFile));
    }

    [Theory]
    [InlineData("archive.tar", ArchiveType.Tar)]
    [InlineData("archive.zip", ArchiveType.Zip)]
    [InlineData("archive.tar.gz", ArchiveType.TarGz)]
    [InlineData("archive.tar.bz2", ArchiveType.TarBz2)]
    [InlineData("archive.tar.lz", ArchiveType.TarLz)]
    [InlineData("archive.gz", ArchiveType.Gz)]
    public async Task TestArchiveCreateExtractSingleFile(string outputFileName, ArchiveType archiveType)
    {
        var archivePath = Path.Combine(_testDirectory, outputFileName);

        var factory = _autoMocker.CreateInstance<ArchiveProcessorFactory>();
        var writer = factory.CreateWriter(archiveType);
        Assert.NotNull(writer);

        await writer.PackAsync(new[] {_testInnerFile}, new string[0],
            _testDirectory, archivePath);

        var isArchiveExists = File.Exists(archivePath);
        Assert.True(isArchiveExists);

        var reader = factory.CreateReader(archiveType);
        Assert.NotNull(reader);

        await reader.ExtractAsync(archivePath, _testExtractDirectory);

        Assert.True(File.Exists(_newInnerFile));
        Assert.Equal(TestInnerFileText, await File.ReadAllTextAsync(_newInnerFile));
    }

    [Fact]
    public async Task TestZipExtractionDoesNotEscapeDestinationDirectory()
    {
        var archivePath = Path.Combine(_testDirectory, "traversal.zip");
        var escapedPath = Path.Combine(_testInnerDirectory, "escaped.txt");
        using (var archive = ZipFile.Open(archivePath, ZipArchiveMode.Create))
        {
            var entry = archive.CreateEntry("../escaped.txt");
            await using var writer = new StreamWriter(entry.Open());
            await writer.WriteAsync("must not escape");
        }

        var factory = _autoMocker.CreateInstance<ArchiveProcessorFactory>();
        var reader = factory.CreateReader(ArchiveType.Zip);

        try
        {
            await reader.ExtractAsync(archivePath, _testExtractDirectory);
        }
        catch (Exception)
        {
            // Rejecting the archive is a valid safe outcome.
        }

        Assert.False(File.Exists(escapedPath));
    }

    [Fact]
    public async Task TestExtractionDoesNotOverwriteExistingFile()
    {
        var archivePath = Path.Combine(_testDirectory, "overwrite.zip");
        var existingPath = Path.Combine(_testExtractDirectory, "existing.txt");
        await File.WriteAllTextAsync(existingPath, "keep me");
        CreateZip(archivePath, ("existing.txt", "replacement"));

        var reader = new ArchiveReader(_autoMocker.GetMock<IFileService>().Object);

        await Assert.ThrowsAsync<InvalidDataException>(() =>
            reader.ExtractAsync(archivePath, _testExtractDirectory));

        Assert.Equal("keep me", await File.ReadAllTextAsync(existingPath));
    }

    [Fact]
    public async Task TestEntryLimitRollsBackFilesCreatedByExtraction()
    {
        var archivePath = Path.Combine(_testDirectory, "too-many-entries.zip");
        var firstOutput = Path.Combine(_testExtractDirectory, "first.txt");
        CreateZip(archivePath, ("first.txt", "first"), ("second.txt", "second"));
        var limits = new ArchiveExtractionLimits
        {
            MaxEntries = 1,
            MaxEntryBytes = 1024,
            MaxTotalBytes = 2048
        };
        var reader = new ArchiveReader(_autoMocker.GetMock<IFileService>().Object, limits);

        await Assert.ThrowsAsync<InvalidDataException>(() =>
            reader.ExtractAsync(archivePath, _testExtractDirectory));

        Assert.False(File.Exists(firstOutput));
        Assert.Empty(Directory.EnumerateFiles(_testExtractDirectory, "*.rikercommander-extract-*.tmp"));
    }

    [Fact]
    public async Task TestActualBytesAreLimitedAndRolledBack()
    {
        var archivePath = Path.Combine(_testDirectory, "oversized.zip");
        var outputPath = Path.Combine(_testExtractDirectory, "large.txt");
        CreateZip(archivePath, ("large.txt", new string('x', 64)));
        var limits = new ArchiveExtractionLimits
        {
            MaxEntries = 10,
            MaxEntryBytes = 32,
            MaxTotalBytes = 32
        };
        var reader = new ArchiveReader(_autoMocker.GetMock<IFileService>().Object, limits);

        await Assert.ThrowsAsync<InvalidDataException>(() =>
            reader.ExtractAsync(archivePath, _testExtractDirectory));

        Assert.False(File.Exists(outputPath));
        Assert.Empty(Directory.EnumerateFiles(_testExtractDirectory, "*.rikercommander-extract-*.tmp"));
    }

    [Fact]
    public async Task TestPreCancelledExtractionDoesNotCreateFiles()
    {
        var archivePath = Path.Combine(_testDirectory, "cancelled.zip");
        var outputPath = Path.Combine(_testExtractDirectory, "cancelled.txt");
        CreateZip(archivePath, ("cancelled.txt", "content"));
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        var reader = new ArchiveReader(_autoMocker.GetMock<IFileService>().Object);

        await Assert.ThrowsAsync<OperationCanceledException>(() =>
            reader.ExtractAsync(archivePath, _testExtractDirectory, cancellation.Token));

        Assert.False(File.Exists(outputPath));
    }

    [Fact]
    public async Task TestCancelledPackingPreservesExistingArchiveAndCleansTemporaryFile()
    {
        var archivePath = Path.Combine(_testDirectory, "existing.zip");
        var originalBytes = new byte[] {1, 2, 3, 4};
        await File.WriteAllBytesAsync(archivePath, originalBytes);
        using var cancellation = new CancellationTokenSource();
        var progress = new InlineProgress(value =>
        {
            if (value > 0 && value < 1)
            {
                cancellation.Cancel();
            }
        });
        var factory = _autoMocker.CreateInstance<ArchiveProcessorFactory>();
        var writer = factory.CreateWriter(ArchiveType.Zip);

        await Assert.ThrowsAsync<OperationCanceledException>(() =>
            writer.PackAsync(
                new[] {_testInnerFile, _testInnerDirectoryFile},
                Array.Empty<string>(),
                _testDirectory,
                archivePath,
                cancellation.Token,
                progress));

        Assert.Equal(originalBytes, await File.ReadAllBytesAsync(archivePath));
        Assert.Empty(Directory.EnumerateFiles(_testDirectory, "*.rikercommander-pack-*.tmp"));
    }

    [Fact]
    public async Task TestArchivePackingProgressIsMonotonicAndCompletes()
    {
        var archivePath = Path.Combine(_testDirectory, "progress.zip");
        var reportedProgress = new List<double>();
        var factory = _autoMocker.CreateInstance<ArchiveProcessorFactory>();
        var writer = factory.CreateWriter(ArchiveType.Zip);

        await writer.PackAsync(
            new[] {_testInnerFile, _testInnerDirectoryFile},
            Array.Empty<string>(),
            _testDirectory,
            archivePath,
            progress: new InlineProgress(reportedProgress.Add));

        Assert.NotEmpty(reportedProgress);
        Assert.Equal(0, reportedProgress.First());
        Assert.Equal(1, reportedProgress.Last());
        Assert.True(reportedProgress.Zip(reportedProgress.Skip(1), (left, right) => right >= left).All(x => x));
    }

    [Fact]
    public async Task TestArchiveExtractionProgressIsMonotonicAndCompletes()
    {
        var archivePath = Path.Combine(_testDirectory, "extract-progress.zip");
        var reportedProgress = new List<double>();
        CreateZip(archivePath, ("first.txt", "first"), ("second.txt", "second"));
        var reader = new ArchiveReader(_autoMocker.GetMock<IFileService>().Object);

        await reader.ExtractAsync(
            archivePath,
            _testExtractDirectory,
            progress: new InlineProgress(reportedProgress.Add));

        Assert.NotEmpty(reportedProgress);
        Assert.Equal(0, reportedProgress.First());
        Assert.Equal(1, reportedProgress.Last());
        Assert.True(reportedProgress.Zip(reportedProgress.Skip(1), (left, right) => right >= left).All(x => x));
    }

    [Fact]
    public async Task ListEntriesReturnsArchivePathsWithoutExtracting()
    {
        var archivePath = Path.Combine(_testDirectory, "list.zip");
        CreateZip(archivePath, ("first.txt", "first"), ("nested/second.txt", "second"));
        var reader = new ArchiveReader(_autoMocker.GetMock<IFileService>().Object);

        var entries = await reader.ListEntriesAsync(archivePath);

        Assert.Contains(entries, entry => entry.Key == "first.txt" && !entry.IsDirectory && entry.Size == 5);
        Assert.Contains(entries, entry => entry.Key == "nested/second.txt" && !entry.IsDirectory && entry.Size == 6);
        Assert.Empty(Directory.EnumerateFiles(_testExtractDirectory));
    }

    [Fact]
    public async Task ExtractSelectedWritesOnlyChosenEntries()
    {
        var archivePath = Path.Combine(_testDirectory, "selected.zip");
        CreateZip(archivePath, ("first.txt", "first"), ("nested/second.txt", "second"));
        var reader = new ArchiveReader(_autoMocker.GetMock<IFileService>().Object);

        await reader.ExtractSelectedAsync(
            archivePath,
            _testExtractDirectory,
            new[] {"nested/second.txt"});

        Assert.False(File.Exists(Path.Combine(_testExtractDirectory, "first.txt")));
        Assert.Equal(
            "second",
            await File.ReadAllTextAsync(Path.Combine(_testExtractDirectory, "nested", "second.txt")));
    }

    [Fact]
    public async Task ExtractSelectedRejectsUnknownEntryAndRollsBack()
    {
        var archivePath = Path.Combine(_testDirectory, "unknown-selection.zip");
        CreateZip(archivePath, ("first.txt", "first"));
        var reader = new ArchiveReader(_autoMocker.GetMock<IFileService>().Object);

        await Assert.ThrowsAsync<InvalidDataException>(() => reader.ExtractSelectedAsync(
            archivePath,
            _testExtractDirectory,
            new[] {"first.txt", "missing.txt"}));

        Assert.False(File.Exists(Path.Combine(_testExtractDirectory, "first.txt")));
    }

    [Fact]
    public async Task TestArchiveReadsEveryFileAndReportsExpandedBytes()
    {
        var archivePath = Path.Combine(_testDirectory, "test.zip");
        CreateZip(archivePath, ("first.txt", "first"), ("second.txt", "second"));
        var reader = new ArchiveReader(_autoMocker.GetMock<IFileService>().Object);

        var result = await reader.TestAsync(archivePath);

        Assert.Equal(2, result.EntryCount);
        Assert.Equal(2, result.FileCount);
        Assert.Equal(11, result.ExpandedBytes);
    }

    [Fact]
    public async Task TestPackingRejectsSourceOutsideSourceDirectory()
    {
        var archivePath = Path.Combine(_testDirectory, "outside.zip");
        var outsideFile = Path.Combine(Directory.GetCurrentDirectory(), $"outside-{Guid.NewGuid():N}.txt");
        await File.WriteAllTextAsync(outsideFile, "outside");

        try
        {
            var factory = _autoMocker.CreateInstance<ArchiveProcessorFactory>();
            var writer = factory.CreateWriter(ArchiveType.Zip);

            await Assert.ThrowsAsync<InvalidDataException>(() => writer.PackAsync(
                new[] {outsideFile},
                Array.Empty<string>(),
                _testDirectory,
                archivePath));
        }
        finally
        {
            File.Delete(outsideFile);
        }

        Assert.False(File.Exists(archivePath));
    }

    public void Dispose() => Directory.Delete(_testDirectory, true);

    private void CreateNodes()
    {
        Directory.CreateDirectory(_testDirectory);
        Directory.CreateDirectory(_testInnerDirectory);
        Directory.CreateDirectory(_testExtractDirectory);
        File.WriteAllText(_testInnerFile, TestInnerFileText);
        File.WriteAllText(_testInnerDirectoryFile, TestInnerDirFileText);
    }

    private void Setup()
    {
        _autoMocker
            .Setup<IFileService, Stream>(m => m.OpenRead(It.IsAny<string>()))
            .Returns<string>(File.OpenRead);
        _autoMocker
            .Setup<IFileService, Stream>(m => m.OpenWrite(It.IsAny<string>()))
            .Returns<string>(File.OpenWrite);
        _autoMocker
            .Setup<IPathService, string>(m => m.GetRelativePath(It.IsAny<string>(), It.IsAny<string>()))
            .Returns<string, string>(Path.GetRelativePath);
        _autoMocker
            .Setup<IDirectoryService, IEnumerable<string>>(m => m.GetFilesRecursively(It.IsAny<string>()))
            .Returns<string>(d => Directory
                .EnumerateFiles(d, "*.*", SearchOption.AllDirectories)
                .ToArray());
    }

    private static void CreateZip(
        string archivePath,
        params (string Name, string Contents)[] entries)
    {
        using var archive = ZipFile.Open(archivePath, ZipArchiveMode.Create);
        foreach (var (name, contents) in entries)
        {
            var entry = archive.CreateEntry(name);
            using var writer = new StreamWriter(entry.Open());
            writer.Write(contents);
        }
    }

    private sealed class InlineProgress : IProgress<double>
    {
        private readonly Action<double> _callback;

        public InlineProgress(Action<double> callback)
        {
            _callback = callback;
        }

        public void Report(double value) => _callback(value);
    }
}