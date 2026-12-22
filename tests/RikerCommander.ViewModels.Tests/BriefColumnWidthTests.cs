using RikerCommander.ViewModels.Implementations.MainWindow.FilePanels;
using Xunit;

namespace RikerCommander.ViewModels.Tests;

public sealed class BriefColumnWidthTests
{
    [Fact]
    public void ShortNamesUseMinimumWidth() =>
        Assert.Equal(160, FilesPanelViewModel.CalculateBriefColumnWidth(3));

    [Fact]
    public void WidthGrowsWithLongestName()
    {
        var shorter = FilesPanelViewModel.CalculateBriefColumnWidth(20);
        var longer = FilesPanelViewModel.CalculateBriefColumnWidth(32);
        Assert.True(longer > shorter);
    }

    [Fact]
    public void VeryLongNamesAreCapped() =>
        Assert.Equal(480, FilesPanelViewModel.CalculateBriefColumnWidth(500));
}
