using System.Linq;
using RikerCommander.ViewModels.Implementations.Dialogs;
using Xunit;

namespace RikerCommander.ViewModels.Tests.Dialogs;

public sealed class ContentComparisonEngineTests
{
    [Fact]
    public void AlignRecognizesInsertedLineWithoutCascadingDifferences()
    {
        var rows = ContentComparisonEngine.Align(
            new[] {"one", "two", "three"},
            new[] {"one", "inserted", "two", "three"});

        Assert.Equal(4, rows.Count);
        Assert.Equal("Right only", rows[1].Status);
        Assert.Null(rows[1].LeftText);
        Assert.Equal("inserted", rows[1].RightText);
        Assert.Equal("Equal", rows[2].Status);
        Assert.Equal("two", rows[2].LeftText);
    }

    [Fact]
    public void AlignRecognizesRemovedLineWithoutCascadingDifferences()
    {
        var rows = ContentComparisonEngine.Align(
            new[] {"one", "removed", "two", "three"},
            new[] {"one", "two", "three"});

        Assert.Equal(4, rows.Count);
        Assert.Equal("Left only", rows[1].Status);
        Assert.Equal("removed", rows[1].LeftText);
        Assert.Null(rows[1].RightText);
        Assert.Equal("Equal", rows[2].Status);
    }

    [Fact]
    public void EditableRowsRebuildEachSideIndependently()
    {
        var rows = ContentComparisonEngine.Align(
            new[] {"alpha", "left"},
            new[] {"alpha", "right"}).ToArray();
        rows[1].RightText = rows[1].LeftText;

        Assert.Equal(new[] {"alpha", "left"}, ContentComparisonEngine.BuildLeft(rows));
        Assert.Equal(new[] {"alpha", "left"}, ContentComparisonEngine.BuildRight(rows));
        Assert.False(rows[1].IsDifferent);
    }

    [Fact]
    public void BuildOmitsAbsentLinesOnTheCorrespondingSide()
    {
        var rows = ContentComparisonEngine.Align(
            new[] {"one", "two"},
            new[] {"one", "inserted", "two"});

        Assert.Equal(new[] {"one", "two"}, ContentComparisonEngine.BuildLeft(rows));
        Assert.Equal(new[] {"one", "inserted", "two"}, ContentComparisonEngine.BuildRight(rows));
    }
}
