using System.Linq;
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
    [InlineData(MenuCommandIds.FindFiles, MenuImplementationStatus.Full)]
    [InlineData(MenuCommandIds.ChangeAttributes, MenuImplementationStatus.Full)]
    [InlineData(MenuCommandIds.VerifyChecksums, MenuImplementationStatus.Full)]
    [InlineData(MenuCommandIds.SearchSeparateProcess, MenuImplementationStatus.Full)]
    [InlineData(MenuCommandIds.DirectoryTree, MenuImplementationStatus.Full)]
    [InlineData(MenuCommandIds.SystemInformation, MenuImplementationStatus.Full)]
    [InlineData(MenuCommandIds.VolumeInformation, MenuImplementationStatus.Full)]
    [InlineData(MenuCommandIds.CombineFiles, MenuImplementationStatus.Full)]
    [InlineData(MenuCommandIds.EncodeFile, MenuImplementationStatus.Full)]
    [InlineData(MenuCommandIds.SplitFile, MenuImplementationStatus.Full)]
    [InlineData(MenuCommandIds.CreateChecksums, MenuImplementationStatus.Full)]
    [InlineData(MenuCommandIds.PrintFile, MenuImplementationStatus.Full)]
    [InlineData(MenuCommandIds.CompareDirectories, MenuImplementationStatus.Full)]
    [InlineData(MenuCommandIds.MarkNewerDifferent, MenuImplementationStatus.Full)]
    [InlineData(MenuCommandIds.BriefView, MenuImplementationStatus.Full)]
    [InlineData(MenuCommandIds.QuickView, MenuImplementationStatus.Full)]
    [InlineData(MenuCommandIds.ThumbnailsView, MenuImplementationStatus.Full)]
    [InlineData(MenuCommandIds.CustomColumns, MenuImplementationStatus.Full)]
    [InlineData(MenuCommandIds.CustomViewModes, MenuImplementationStatus.Full)]
    [InlineData(MenuCommandIds.CustomFilter, MenuImplementationStatus.Full)]
    [InlineData(MenuCommandIds.OpenWith, MenuImplementationStatus.Full)]
    [InlineData(MenuCommandIds.ConfigureInternalAssociations, MenuImplementationStatus.Full)]
    [InlineData(MenuCommandIds.CompareContents, MenuImplementationStatus.Full)]
    [InlineData(MenuCommandIds.SynchronizeDirectories, MenuImplementationStatus.Full)]
    [InlineData(MenuCommandIds.Copy, MenuImplementationStatus.Full)]
    [InlineData(MenuCommandIds.CopySamePanel, MenuImplementationStatus.Full)]
    [InlineData(MenuCommandIds.Move, MenuImplementationStatus.Full)]
    [InlineData(MenuCommandIds.MultiRename, MenuImplementationStatus.Full)]
    [InlineData(MenuCommandIds.View, MenuImplementationStatus.Full)]
    [InlineData(MenuCommandIds.CalculateOccupiedSpace, MenuImplementationStatus.Full)]
    [InlineData(MenuCommandIds.ShowOccupiedSpace, MenuImplementationStatus.Full)]
    [InlineData(MenuCommandIds.PrintDirectory, MenuImplementationStatus.Full)]
    [InlineData(MenuCommandIds.PrintDirectoryRecursive, MenuImplementationStatus.Full)]
    [InlineData(MenuCommandIds.ShowProperties, MenuImplementationStatus.Full)]
    [InlineData(MenuCommandIds.CompareContentsInternal, MenuImplementationStatus.Full)]
    [InlineData(MenuCommandIds.Pack, MenuImplementationStatus.Full)]
    [InlineData(MenuCommandIds.Extract, MenuImplementationStatus.Full)]
    [InlineData(MenuCommandIds.TestArchives, MenuImplementationStatus.Full)]
    [InlineData(MenuCommandIds.OpenSelfExtractingArchive, MenuImplementationStatus.Full)]
    [InlineData(MenuCommandIds.DecodeFile, MenuImplementationStatus.Full)]
    [InlineData(MenuCommandIds.Settings, MenuImplementationStatus.Full)]
    [InlineData(MenuCommandIds.AssociateWindows, MenuImplementationStatus.Full)]
    [InlineData(MenuCommandIds.ArchiveSettings, MenuImplementationStatus.Full)]
    [InlineData(MenuCommandIds.ShowAdminShares, MenuImplementationStatus.Full)]
    [InlineData(MenuCommandIds.SendEmail, MenuImplementationStatus.Full)]
    [InlineData(MenuCommandIds.PortConnection, MenuImplementationStatus.Full)]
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
    public void EveryMenuCommandIsFullyImplemented()
    {
        var commandIds = typeof(MenuCommandIds).GetFields(System.Reflection.BindingFlags.Public |
                                                           System.Reflection.BindingFlags.Static)
            .Where(field => field.IsLiteral && field.FieldType == typeof(string))
            .Select(field => (string) field.GetRawConstantValue());

        Assert.All(commandIds, commandId =>
            Assert.Equal(MenuImplementationStatus.Full, MenuImplementationCatalog.GetStatus(commandId)));
    }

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
