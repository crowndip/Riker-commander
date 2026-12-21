using RikerCommander.Services.Abstractions.Models;
using RikerCommander.ViewModels.Implementations.Menu;
using Xunit;

namespace RikerCommander.ViewModels.Tests;

public class MenuImplementationCatalogTests
{
    [Theory]
    [InlineData(MenuCommandIds.SelectAll, MenuImplementationStatus.Full)]
    [InlineData(MenuCommandIds.SelectGroup, MenuImplementationStatus.Full)]
    [InlineData(MenuCommandIds.UnselectGroup, MenuImplementationStatus.Full)]
    [InlineData(MenuCommandIds.Delete, MenuImplementationStatus.Full)]
    [InlineData(MenuCommandIds.NotYetImplemented, MenuImplementationStatus.Full)]
    [InlineData(MenuCommandIds.FindFiles, MenuImplementationStatus.Partial)]
    [InlineData(MenuCommandIds.VerifyChecksums, MenuImplementationStatus.Full)]
    [InlineData(MenuCommandIds.SearchSeparateProcess, MenuImplementationStatus.Full)]
    [InlineData(MenuCommandIds.DirectoryTree, MenuImplementationStatus.Full)]
    [InlineData(MenuCommandIds.SystemInformation, MenuImplementationStatus.Full)]
    [InlineData(MenuCommandIds.VolumeInformation, MenuImplementationStatus.Full)]
    [InlineData(MenuCommandIds.Settings, MenuImplementationStatus.Partial)]
    [InlineData(MenuCommandIds.AssociateWindows, MenuImplementationStatus.Partial)]
    [InlineData(MenuCommandIds.ArchiveSettings, MenuImplementationStatus.Partial)]
    [InlineData(MenuCommandIds.ShowAdminShares, MenuImplementationStatus.Partial)]
    [InlineData(MenuCommandIds.SendEmail, MenuImplementationStatus.Partial)]
    [InlineData(MenuCommandIds.PortConnection, MenuImplementationStatus.Missing)]
    [InlineData(MenuCommandIds.TreeView, MenuImplementationStatus.Full)]
    [InlineData(MenuCommandIds.ShowPrograms, MenuImplementationStatus.Full)]
    [InlineData(MenuCommandIds.SortName, MenuImplementationStatus.Full)]
    [InlineData(MenuCommandIds.SortExtension, MenuImplementationStatus.Full)]
    [InlineData(null, MenuImplementationStatus.Full)]
    public void GetStatusReturnsTrackerRating(string commandId, MenuImplementationStatus expected) =>
        Assert.Equal(expected, MenuImplementationCatalog.GetStatus(commandId));

    [Theory]
    [InlineData(MenuImplementationStatus.Full, MenuImplementationFilter.FullyImplemented, true)]
    [InlineData(MenuImplementationStatus.Partial, MenuImplementationFilter.FullyImplemented, false)]
    [InlineData(MenuImplementationStatus.Missing, MenuImplementationFilter.FullyImplemented, false)]
    [InlineData(MenuImplementationStatus.Full, MenuImplementationFilter.IncludePartial, true)]
    [InlineData(MenuImplementationStatus.Partial, MenuImplementationFilter.IncludePartial, true)]
    [InlineData(MenuImplementationStatus.Missing, MenuImplementationFilter.IncludePartial, false)]
    [InlineData(MenuImplementationStatus.Full, MenuImplementationFilter.All, true)]
    [InlineData(MenuImplementationStatus.Partial, MenuImplementationFilter.All, true)]
    [InlineData(MenuImplementationStatus.Missing, MenuImplementationFilter.All, true)]
    public void IsVisibleFollowsFilter(MenuImplementationStatus status, MenuImplementationFilter filter, bool expected) =>
        Assert.Equal(expected, MenuImplementationCatalog.IsVisible(status, filter));

    [Fact]
    public void PrefixesUseOneAsteriskForPartialAndTwoForMissing()
    {
        Assert.Equal(string.Empty, MenuImplementationCatalog.GetPrefix(MenuImplementationStatus.Full));
        Assert.Equal("* ", MenuImplementationCatalog.GetPrefix(MenuImplementationStatus.Partial));
        Assert.Equal("** ", MenuImplementationCatalog.GetPrefix(MenuImplementationStatus.Missing));
    }

    [Fact]
    public void DefaultFilterShowsOnlyFullyImplementedItems() =>
        Assert.Equal(MenuImplementationFilter.FullyImplemented, default(MenuImplementationFilter));
}
