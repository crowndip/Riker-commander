using System;
using System.IO;
using System.Linq;
using RikerCommander.ViewModels.Implementations.Menu;
using Xunit;

namespace RikerCommander.ViewModels.Tests;

public sealed class FileSystemAnalysisTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "rikercommander-analysis-" + Guid.NewGuid().ToString("N"));

    public FileSystemAnalysisTests() => Directory.CreateDirectory(_root);

    [Fact]
    public void CalculateSizeCountsNestedFilesAndDirectories()
    {
        File.WriteAllBytes(Path.Combine(_root, "one.bin"), new byte[7]);
        var child = Directory.CreateDirectory(Path.Combine(_root, "child")).FullName;
        File.WriteAllBytes(Path.Combine(child, "two.bin"), new byte[11]);

        var result = FileSystemAnalysis.CalculateSize(_root);

        Assert.Equal(18, result.Bytes);
        Assert.Equal(2, result.FileCount);
        Assert.Equal(2, result.DirectoryCount);
        Assert.Equal(0, result.SkippedEntries);
        Assert.False(result.IsTruncated);
    }

    [Fact]
    public void CalculateSizeSupportsSingleFile()
    {
        var path = Path.Combine(_root, "single.bin");
        File.WriteAllBytes(path, new byte[23]);

        var result = FileSystemAnalysis.CalculateSize(path);

        Assert.Equal(23, result.Bytes);
        Assert.Equal(1, result.FileCount);
        Assert.Equal(0, result.DirectoryCount);
    }

    [Fact]
    public void CalculateSizeReportsTruncationAtBound()
    {
        File.WriteAllBytes(Path.Combine(_root, "one.bin"), new byte[1]);
        File.WriteAllBytes(Path.Combine(_root, "two.bin"), new byte[1]);

        var result = FileSystemAnalysis.CalculateSize(_root, 1);

        Assert.True(result.IsTruncated);
    }

    [Fact]
    public void CalculateSizeHonorsEntryBoundInFlatDirectory()
    {
        File.WriteAllBytes(Path.Combine(_root, "one.bin"), new byte[1]);
        File.WriteAllBytes(Path.Combine(_root, "two.bin"), new byte[2]);
        File.WriteAllBytes(Path.Combine(_root, "three.bin"), new byte[3]);

        var result = FileSystemAnalysis.CalculateSize(_root, 2);

        Assert.Equal(2, result.FileCount);
        Assert.Contains(result.Bytes, new long[] {3, 4, 5});
        Assert.True(result.IsTruncated);
    }

    [Fact]
    public void EnumerateFilesIncludesSelectedDirectoryContentsRecursively()
    {
        var directFile = Path.Combine(_root, "direct.txt");
        var nestedDirectory = Directory.CreateDirectory(Path.Combine(_root, "nested")).FullName;
        var nestedFile = Path.Combine(nestedDirectory, "nested.txt");
        File.WriteAllText(directFile, "direct");
        File.WriteAllText(nestedFile, "nested");

        var result = FileSystemAnalysis.EnumerateFiles(new[] {_root});

        Assert.Equal(new[] {directFile, nestedFile}.OrderBy(path => path), result.Files.OrderBy(path => path));
        Assert.Equal(0, result.SkippedEntries);
        Assert.False(result.IsTruncated);
    }

    [Fact]
    public void EnumerateFilesCanLimitFolderSelectionToDirectFiles()
    {
        var directFile = Path.Combine(_root, "direct.txt");
        var nestedDirectory = Directory.CreateDirectory(Path.Combine(_root, "nested")).FullName;
        File.WriteAllText(directFile, "direct");
        File.WriteAllText(Path.Combine(nestedDirectory, "nested.txt"), "nested");

        var result = FileSystemAnalysis.EnumerateFiles(new[] {_root}, recursive: false);

        Assert.Equal(new[] {directFile}, result.Files);
        Assert.Equal(0, result.SkippedEntries);
        Assert.False(result.IsTruncated);
    }

    [Fact]
    public void EnumerateFilesDoesNotCountOverlappingSelectionsTwice()
    {
        var file = Path.Combine(_root, "selected.txt");
        File.WriteAllText(file, "content");

        var result = FileSystemAnalysis.EnumerateFiles(new[] {_root, file}, maximumEntries: 1);

        Assert.Equal(new[] {file}, result.Files);
        Assert.False(result.IsTruncated);
    }

    [Fact]
    public void EnumerateFilesReportsEntryLimit()
    {
        File.WriteAllText(Path.Combine(_root, "one.txt"), "one");
        File.WriteAllText(Path.Combine(_root, "two.txt"), "two");

        var result = FileSystemAnalysis.EnumerateFiles(new[] {_root}, maximumEntries: 1);

        Assert.Single(result.Files);
        Assert.True(result.IsTruncated);
    }

    [Fact]
    public void BuildDirectoryTreeReturnsIndexedNavigablePaths()
    {
        Directory.CreateDirectory(Path.Combine(_root, "Bravo"));
        Directory.CreateDirectory(Path.Combine(_root, "Alpha", "Nested"));

        var result = FileSystemAnalysis.BuildDirectoryTree(_root);

        Assert.Equal(_root, result.Entries[0].Path);
        Assert.Equal(0, result.Entries[0].Index);
        Assert.Equal(new[] {"Alpha", "Nested", "Bravo"}, result.Entries.Skip(1).Select(entry => entry.Name).ToArray());
        Assert.Equal(new[] {1, 2, 1}, result.Entries.Skip(1).Select(entry => entry.Depth).ToArray());
        Assert.Equal(Enumerable.Range(0, result.Entries.Count), result.Entries.Select(entry => entry.Index));
    }

    [Fact]
    public void BuildDirectoryTreeHonorsDirectoryBound()
    {
        Directory.CreateDirectory(Path.Combine(_root, "one"));
        Directory.CreateDirectory(Path.Combine(_root, "two"));

        var result = FileSystemAnalysis.BuildDirectoryTree(_root, 2);

        Assert.Equal(2, result.Entries.Count);
        Assert.True(result.IsTruncated);
    }

    public void Dispose()
    {
        try
        {
            Directory.Delete(_root, true);
        }
        catch
        {
            // Best-effort test cleanup.
        }
    }
}
