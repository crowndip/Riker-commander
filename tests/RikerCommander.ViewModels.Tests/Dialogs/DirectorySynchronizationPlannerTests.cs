using System;
using System.IO;
using System.Linq;
using RikerCommander.ViewModels.Implementations.Dialogs;
using Xunit;

namespace RikerCommander.ViewModels.Tests.Dialogs;

public sealed class DirectorySynchronizationPlannerTests : IDisposable
{
    private readonly string _root;
    private readonly string _left;
    private readonly string _right;

    public DirectorySynchronizationPlannerTests()
    {
        _root = Path.Combine(Path.GetTempPath(), $"rikercommander-sync-{Guid.NewGuid():N}");
        _left = Path.Combine(_root, "left");
        _right = Path.Combine(_root, "right");
        Directory.CreateDirectory(_left);
        Directory.CreateDirectory(_right);
    }

    [Fact]
    public void LeftToRightPlanPreviewsCopiesAndOptionalDeletion()
    {
        File.WriteAllText(Path.Combine(_left, "left.txt"), "left");
        File.WriteAllText(Path.Combine(_right, "right.txt"), "right");

        var plan = DirectorySynchronizationPlanner.Build(
            _left, _right, DirectorySynchronizationMode.LeftToRight, "*", "", 2, true);

        Assert.Equal(2, plan.Count);
        Assert.Equal(DirectorySynchronizationAction.CopyLeftToRight,
            plan.Single(item => item.RelativePath == "left.txt").Action);
        Assert.Equal(DirectorySynchronizationAction.DeleteRight,
            plan.Single(item => item.RelativePath == "right.txt").Action);
        Assert.All(plan, item => Assert.True(item.IsSelected));
    }

    [Fact]
    public void MasksLimitThePreview()
    {
        File.WriteAllText(Path.Combine(_left, "keep.txt"), "left");
        File.WriteAllText(Path.Combine(_left, "skip.log"), "left");
        File.WriteAllText(Path.Combine(_left, "excluded.txt"), "left");

        var plan = DirectorySynchronizationPlanner.Build(
            _left, _right, DirectorySynchronizationMode.LeftToRight,
            "*.txt", "excluded*", 2, false);

        var item = Assert.Single(plan);
        Assert.Equal("keep.txt", item.RelativePath);
    }

    [Theory]
    [InlineData(false, DirectorySynchronizationAction.None)]
    [InlineData(true, DirectorySynchronizationAction.CopyLeftToRight)]
    public void ContentComparisonFindsSameSizeAndTimestampDifferences(
        bool compareFileContents, DirectorySynchronizationAction expectedAction)
    {
        var leftPath = Path.Combine(_left, "same-metadata.txt");
        var rightPath = Path.Combine(_right, "same-metadata.txt");
        File.WriteAllText(leftPath, "left");
        File.WriteAllText(rightPath, "rght");
        var timestamp = DateTime.UtcNow.AddMinutes(-5);
        File.SetLastWriteTimeUtc(leftPath, timestamp);
        File.SetLastWriteTimeUtc(rightPath, timestamp);

        var item = Assert.Single(DirectorySynchronizationPlanner.Build(
            _left, _right, DirectorySynchronizationMode.LeftToRight, "*", "", 2, false, compareFileContents));

        Assert.Equal(expectedAction, item.Action);
    }

    [Fact]
    public void ContentComparisonIgnoresTimestampDifferencesWhenContentsMatch()
    {
        var leftPath = Path.Combine(_left, "same-content.txt");
        var rightPath = Path.Combine(_right, "same-content.txt");
        File.WriteAllText(leftPath, "identical content");
        File.WriteAllText(rightPath, "identical content");
        var timestamp = DateTime.UtcNow.AddMinutes(-5);
        File.SetLastWriteTimeUtc(leftPath, timestamp);
        File.SetLastWriteTimeUtc(rightPath, timestamp.AddHours(1));

        var item = Assert.Single(DirectorySynchronizationPlanner.Build(
            _left, _right, DirectorySynchronizationMode.LeftToRight, "*", "", 2, false, true));

        Assert.Equal(DirectorySynchronizationAction.None, item.Action);
    }

    [Fact]
    public void NewerWinsUsesToleranceAndReportsEqualTimestampConflict()
    {
        var leftPath = Path.Combine(_left, "data.txt");
        var rightPath = Path.Combine(_right, "data.txt");
        File.WriteAllText(leftPath, "left is different");
        File.WriteAllText(rightPath, "right");
        var timestamp = DateTime.UtcNow.AddMinutes(-5);
        File.SetLastWriteTimeUtc(leftPath, timestamp);
        File.SetLastWriteTimeUtc(rightPath, timestamp);

        var conflict = Assert.Single(DirectorySynchronizationPlanner.Build(
            _left, _right, DirectorySynchronizationMode.NewerWins, "*", "", 2, false));
        Assert.Equal(DirectorySynchronizationAction.Conflict, conflict.Action);
        Assert.False(conflict.IsSelected);

        File.SetLastWriteTimeUtc(leftPath, timestamp.AddSeconds(10));
        var newer = Assert.Single(DirectorySynchronizationPlanner.Build(
            _left, _right, DirectorySynchronizationMode.NewerWins, "*", "", 2, false));
        Assert.Equal(DirectorySynchronizationAction.CopyLeftToRight, newer.Action);
    }

    public void Dispose()
    {
        if (Directory.Exists(_root))
        {
            Directory.Delete(_root, true);
        }
    }
}
