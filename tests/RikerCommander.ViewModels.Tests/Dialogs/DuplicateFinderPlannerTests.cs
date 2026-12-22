using System;
using System.IO;
using System.Linq;
using System.Threading;
using RikerCommander.ViewModels.Implementations.Dialogs;
using Xunit;

namespace RikerCommander.ViewModels.Tests.Dialogs;

public sealed class DuplicateFinderPlannerTests : IDisposable
{
    private readonly string _root;

    public DuplicateFinderPlannerTests()
    {
        _root = Path.Combine(Path.GetTempPath(), $"rikercommander-dupes-{Guid.NewGuid():N}");
        Directory.CreateDirectory(_root);
    }

    public void Dispose()
    {
        try
        {
            Directory.Delete(_root, recursive: true);
        }
        catch (IOException)
        {
        }
    }

    private string WriteFile(string name, string content)
    {
        var path = Path.Combine(_root, name);
        File.WriteAllText(path, content);
        return path;
    }

    [Fact]
    public void FilesWithIdenticalContentAreGroupedTogether()
    {
        var a = WriteFile("a.txt", "duplicate content");
        var b = WriteFile("b.txt", "duplicate content");
        var unique = WriteFile("c.txt", "unique content");

        var groups = DuplicateFinderPlanner.Build(new[] {a, b, unique});

        var group = Assert.Single(groups);
        Assert.Equal(2, group.Entries.Count);
        Assert.Contains(group.Entries, entry => entry.Path == a);
        Assert.Contains(group.Entries, entry => entry.Path == b);
    }

    [Fact]
    public void FilesWithDifferentSizesAreNeverGrouped()
    {
        var a = WriteFile("a.txt", "short");
        var b = WriteFile("b.txt", "a somewhat longer string");

        var groups = DuplicateFinderPlanner.Build(new[] {a, b});

        Assert.Empty(groups);
    }

    [Fact]
    public void SameSizeDifferentContentIsNotGrouped()
    {
        var a = WriteFile("a.txt", "AAAAA");
        var b = WriteFile("b.txt", "BBBBB");

        var groups = DuplicateFinderPlanner.Build(new[] {a, b});

        Assert.Empty(groups);
    }

    [Fact]
    public void FilesSmallerThanMinimumSizeAreExcluded()
    {
        var a = WriteFile("a.txt", "tiny");
        var b = WriteFile("b.txt", "tiny");

        var groups = DuplicateFinderPlanner.Build(new[] {a, b}, minimumSizeBytes: 1000);

        Assert.Empty(groups);
    }

    [Fact]
    public void DuplicatePathsInInputAreDeduplicatedBeforeGrouping()
    {
        var a = WriteFile("a.txt", "duplicate content");
        var b = WriteFile("b.txt", "duplicate content");

        var groups = DuplicateFinderPlanner.Build(new[] {a, a, b});

        var group = Assert.Single(groups);
        Assert.Equal(2, group.Entries.Count);
    }

    [Fact]
    public void GroupsAreOrderedByReclaimableSpaceDescending()
    {
        var smallA = WriteFile("small-a.txt", "xx");
        var smallB = WriteFile("small-b.txt", "xx");
        var bigA = WriteFile("big-a.txt", new string('z', 5000));
        var bigB = WriteFile("big-b.txt", new string('z', 5000));

        var groups = DuplicateFinderPlanner.Build(new[] {smallA, smallB, bigA, bigB});

        Assert.Equal(2, groups.Count);
        Assert.True(groups[0].ReclaimableBytes >= groups[1].ReclaimableBytes);
        Assert.Equal(5000, groups[0].SizeBytes);
    }

    [Fact]
    public void ThreeIdenticalFilesFormASingleGroupOfThree()
    {
        var a = WriteFile("a.txt", "triplet");
        var b = WriteFile("b.txt", "triplet");
        var c = WriteFile("c.txt", "triplet");

        var groups = DuplicateFinderPlanner.Build(new[] {a, b, c});

        var group = Assert.Single(groups);
        Assert.Equal(3, group.Entries.Count);
        Assert.Equal(group.SizeBytes * 2, group.ReclaimableBytes);
    }

    [Fact]
    public void NullFilesThrows()
    {
        Assert.Throws<ArgumentNullException>(() => DuplicateFinderPlanner.Build(null));
    }

    [Fact]
    public void NegativeMinimumSizeThrows()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            DuplicateFinderPlanner.Build(Array.Empty<string>(), minimumSizeBytes: -1));
    }

    [Fact]
    public void MissingFilesAreSkippedGracefully()
    {
        var missing = Path.Combine(_root, "missing.txt");

        var groups = DuplicateFinderPlanner.Build(new[] {missing});

        Assert.Empty(groups);
    }

    [Fact]
    public void EmptyFilesAreGroupedWhenMinimumSizeAllowsThem()
    {
        var a = WriteFile("a.txt", string.Empty);
        var b = WriteFile("b.txt", string.Empty);

        var groups = DuplicateFinderPlanner.Build(new[] {a, b}, minimumSizeBytes: 0);

        var group = Assert.Single(groups);
        Assert.Equal(2, group.Entries.Count);
        Assert.Equal(0, group.SizeBytes);
    }

    [Fact]
    public void DuplicateFileNamesInDifferentDirectoriesAreStillGrouped()
    {
        var leftDirectory = Directory.CreateDirectory(Path.Combine(_root, "left")).FullName;
        var rightDirectory = Directory.CreateDirectory(Path.Combine(_root, "right")).FullName;
        var left = Path.Combine(leftDirectory, "same-name.txt");
        var right = Path.Combine(rightDirectory, "same-name.txt");
        File.WriteAllText(left, "same content");
        File.WriteAllText(right, "same content");

        var groups = DuplicateFinderPlanner.Build(new[] {left, right});

        var group = Assert.Single(groups);
        Assert.Equal(2, group.Entries.Count);
    }

    [Fact]
    public void CancellationStopsTheScan()
    {
        var a = WriteFile("a.txt", "duplicate");
        var b = WriteFile("b.txt", "duplicate");
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();

        Assert.Throws<OperationCanceledException>(() =>
            DuplicateFinderPlanner.Build(new[] {a, b}, cancellationToken: cancellation.Token));
    }

    [Fact]
    public void VerifyByteForByteConfirmsGenuineDuplicates()
    {
        var a = WriteFile("a.txt", "duplicate content");
        var b = WriteFile("b.txt", "duplicate content");

        var groups = DuplicateFinderPlanner.Build(new[] {a, b}, verifyByteForByte: true);

        var group = Assert.Single(groups);
        Assert.Equal(2, group.Entries.Count);
    }
}
