using RikerCommander.Services.Abstractions.Models;
using RikerCommander.ViewModels.Implementations.Menu;
using Xunit;

namespace RikerCommander.ViewModels.Tests;

public class MenuImplementationCatalogTests
{
    [Theory]
    [InlineData(MenuCommandIds.SelectAll, MenuImplementationStatus.Full)]
    [InlineData(MenuCommandIds.NotYetImplemented, MenuImplementationStatus.Full)]
    [InlineData(MenuCommandIds.FindDuplicateFiles, MenuImplementationStatus.Partial)]
    [InlineData(MenuCommandIds.VerifyChecksums, MenuImplementationStatus.Full)]
    [InlineData(MenuCommandIds.SystemInformation, MenuImplementationStatus.Full)]
    [InlineData(MenuCommandIds.VolumeInformation, MenuImplementationStatus.Full)]
    [InlineData(MenuCommandIds.CombineFiles, MenuImplementationStatus.Full)]
    [InlineData(MenuCommandIds.EncodeFile, MenuImplementationStatus.Full)]
    [InlineData(MenuCommandIds.SplitFile, MenuImplementationStatus.Full)]
    [InlineData(MenuCommandIds.CreateChecksums, MenuImplementationStatus.Full)]
    [InlineData(MenuCommandIds.PrintFile, MenuImplementationStatus.Full)]
    [InlineData(MenuCommandIds.BriefView, MenuImplementationStatus.Full)]
    [InlineData(MenuCommandIds.AssociateWindows, MenuImplementationStatus.Full)]
    [InlineData(MenuCommandIds.SendEmail, MenuImplementationStatus.Full)]
    [InlineData(MenuCommandIds.ShowPrograms, MenuImplementationStatus.Full)]
    [InlineData(MenuCommandIds.SortName, MenuImplementationStatus.Full)]
    [InlineData(MenuCommandIds.SortExtension, MenuImplementationStatus.Full)]
    [InlineData(MenuCommandIds.SelectGroup, MenuImplementationStatus.Partial)]
    [InlineData(MenuCommandIds.UnselectGroup, MenuImplementationStatus.Partial)]
    [InlineData(MenuCommandIds.SelectGroupWithDirectories, MenuImplementationStatus.Partial)]
    [InlineData(MenuCommandIds.UnselectGroupFilesOnly, MenuImplementationStatus.Partial)]
    [InlineData(MenuCommandIds.Delete, MenuImplementationStatus.Partial)]
    [InlineData(MenuCommandIds.NewDirectory, MenuImplementationStatus.Partial)]
    [InlineData(MenuCommandIds.PasteClipboard, MenuImplementationStatus.Partial)]
    [InlineData(MenuCommandIds.FindFiles, MenuImplementationStatus.Partial)]
    [InlineData(MenuCommandIds.ChangeAttributes, MenuImplementationStatus.Partial)]
    [InlineData(MenuCommandIds.SearchSeparateProcess, MenuImplementationStatus.Partial)]
    [InlineData(MenuCommandIds.DirectoryTree, MenuImplementationStatus.Partial)]
    [InlineData(MenuCommandIds.CompareDirectories, MenuImplementationStatus.Partial)]
    [InlineData(MenuCommandIds.MarkNewerDifferent, MenuImplementationStatus.Partial)]
    [InlineData(MenuCommandIds.QuickView, MenuImplementationStatus.Partial)]
    [InlineData(MenuCommandIds.ThumbnailsView, MenuImplementationStatus.Partial)]
    [InlineData(MenuCommandIds.CustomColumns, MenuImplementationStatus.Partial)]
    [InlineData(MenuCommandIds.CustomViewModes, MenuImplementationStatus.Partial)]
    [InlineData(MenuCommandIds.CustomFilter, MenuImplementationStatus.Partial)]
    [InlineData(MenuCommandIds.OpenWith, MenuImplementationStatus.Partial)]
    [InlineData(MenuCommandIds.ConfigureInternalAssociations, MenuImplementationStatus.Partial)]
    [InlineData(MenuCommandIds.CompareContents, MenuImplementationStatus.Partial)]
    [InlineData(MenuCommandIds.SynchronizeDirectories, MenuImplementationStatus.Partial)]
    [InlineData(MenuCommandIds.Copy, MenuImplementationStatus.Partial)]
    [InlineData(MenuCommandIds.CopySamePanel, MenuImplementationStatus.Partial)]
    [InlineData(MenuCommandIds.Move, MenuImplementationStatus.Partial)]
    [InlineData(MenuCommandIds.MultiRename, MenuImplementationStatus.Partial)]
    [InlineData(MenuCommandIds.View, MenuImplementationStatus.Partial)]
    [InlineData(MenuCommandIds.CalculateOccupiedSpace, MenuImplementationStatus.Partial)]
    [InlineData(MenuCommandIds.ShowOccupiedSpace, MenuImplementationStatus.Partial)]
    [InlineData(MenuCommandIds.PrintDirectory, MenuImplementationStatus.Partial)]
    [InlineData(MenuCommandIds.PrintDirectoryRecursive, MenuImplementationStatus.Partial)]
    [InlineData(MenuCommandIds.ShowProperties, MenuImplementationStatus.Partial)]
    [InlineData(MenuCommandIds.CompareContentsInternal, MenuImplementationStatus.Partial)]
    [InlineData(MenuCommandIds.Pack, MenuImplementationStatus.Partial)]
    [InlineData(MenuCommandIds.Extract, MenuImplementationStatus.Partial)]
    [InlineData(MenuCommandIds.TestArchives, MenuImplementationStatus.Partial)]
    [InlineData(MenuCommandIds.OpenSelfExtractingArchive, MenuImplementationStatus.Partial)]
    [InlineData(MenuCommandIds.DecodeFile, MenuImplementationStatus.Partial)]
    [InlineData(MenuCommandIds.Settings, MenuImplementationStatus.Partial)]
    [InlineData(MenuCommandIds.ArchiveSettings, MenuImplementationStatus.Partial)]
    [InlineData(MenuCommandIds.ShowAdminShares, MenuImplementationStatus.Partial)]
    [InlineData(MenuCommandIds.PortConnection, MenuImplementationStatus.Partial)]
    [InlineData(MenuCommandIds.TreeView, MenuImplementationStatus.Partial)]
    [InlineData(MenuCommandIds.SeparateTree, MenuImplementationStatus.Partial)]
    [InlineData(MenuCommandIds.BranchView, MenuImplementationStatus.Partial)]
    [InlineData(MenuCommandIds.BackgroundTransferManager, MenuImplementationStatus.Partial)]
    [InlineData(MenuCommandIds.SwapPanels, MenuImplementationStatus.Partial)]
    [InlineData(MenuCommandIds.EqualizePanels, MenuImplementationStatus.Partial)]
    [InlineData(MenuCommandIds.DirectoryHotlist, MenuImplementationStatus.Partial)]
    [InlineData(MenuCommandIds.EditComments, MenuImplementationStatus.Partial)]
    [InlineData(MenuCommandIds.NetworkConnections, MenuImplementationStatus.Partial)]
    [InlineData(MenuCommandIds.ShareDirectory, MenuImplementationStatus.Partial)]
    [InlineData(MenuCommandIds.UnshareDirectory, MenuImplementationStatus.Partial)]
    [InlineData(MenuCommandIds.ConnectFtp, MenuImplementationStatus.Partial)]
    [InlineData(MenuCommandIds.NewFtpConnection, MenuImplementationStatus.Partial)]
    [InlineData(MenuCommandIds.ToggleFtpHiddenFiles, MenuImplementationStatus.Partial)]
    [InlineData(MenuCommandIds.FtpDownloadFromList, MenuImplementationStatus.Partial)]
    [InlineData(MenuCommandIds.MapNetworkDrive, MenuImplementationStatus.Partial)]
    [InlineData(MenuCommandIds.UnmapNetworkDrive, MenuImplementationStatus.Partial)]
    [InlineData(MenuCommandIds.ConfigureButtonBar, MenuImplementationStatus.Partial)]
    [InlineData(MenuCommandIds.ConfigureMainMenu, MenuImplementationStatus.Partial)]
    [InlineData(MenuCommandIds.EditSettingsFiles, MenuImplementationStatus.Partial)]
    [InlineData(MenuCommandIds.SaveSettings, MenuImplementationStatus.Partial)]
    [InlineData(MenuCommandIds.ConfigureHotkeys, MenuImplementationStatus.Partial)]
    [InlineData(MenuCommandIds.ConfigurePlugins, MenuImplementationStatus.Partial)]
    [InlineData(MenuCommandIds.RunUserCommand, MenuImplementationStatus.Partial)]
    [InlineData(MenuCommandIds.EditStartMenu, MenuImplementationStatus.Partial)]
    [InlineData(MenuCommandIds.ChangeStartMenu, MenuImplementationStatus.Partial)]
    [InlineData(MenuCommandIds.Help, MenuImplementationStatus.Partial)]
    [InlineData(MenuCommandIds.KeyboardShortcuts, MenuImplementationStatus.Partial)]
    [InlineData(null, MenuImplementationStatus.Full)]
    public void GetStatusReturnsTrackerRating(string commandId, MenuImplementationStatus expected)
    {
        var status = MenuImplementationCatalog.GetStatus(commandId);
        Assert.Equal(expected, status);
        Assert.Equal(expected == MenuImplementationStatus.Partial ? "* " : string.Empty,
            MenuImplementationCatalog.GetPrefix(status));
        Assert.Equal(expected == MenuImplementationStatus.Full,
            MenuImplementationCatalog.IsVisible(status, MenuImplementationFilter.FullyImplemented));
        Assert.True(MenuImplementationCatalog.IsVisible(status, MenuImplementationFilter.IncludePartial));
    }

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

    [Theory]
    [InlineData("pack", MenuImplementationStatus.Partial)]
    [InlineData("CONFIGUREPLUGINS", MenuImplementationStatus.Partial)]
    [InlineData("selectall", MenuImplementationStatus.Full)]
    [InlineData("", MenuImplementationStatus.Full)]
    [InlineData(" ", MenuImplementationStatus.Full)]
    public void RatingsAreCaseInsensitiveAndAllowUnidentifiedHeaders(string commandId,
        MenuImplementationStatus expected) =>
        Assert.Equal(expected, MenuImplementationCatalog.GetStatus(commandId));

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
