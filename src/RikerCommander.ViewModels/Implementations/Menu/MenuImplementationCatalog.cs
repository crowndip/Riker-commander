using System;
using System.Collections.Generic;
using RikerCommander.Services.Abstractions.Models;

namespace RikerCommander.ViewModels.Implementations.Menu;

public enum MenuImplementationStatus
{
    Full = 0,
    Partial = 1,
    Missing = 2
}

/// <summary>
/// Implementation status of the main-menu commands, taken from
/// docs/TOTAL_COMMANDER_COMPATIBILITY_TRACKER.md ("Partial" and "Not complete" ratings).
/// Commands that are not listed are fully implemented.
/// </summary>
public static class MenuImplementationCatalog
{
    private static readonly HashSet<string> PartialIds = new(StringComparer.OrdinalIgnoreCase)
    {
        MenuCommandIds.ChangeAttributes,
        MenuCommandIds.ShowProperties,
        MenuCommandIds.OpenWith,
        MenuCommandIds.ConfigureInternalAssociations,
        MenuCommandIds.CalculateOccupiedSpace,
        MenuCommandIds.ShowOccupiedSpace,
        MenuCommandIds.FindFiles,
        MenuCommandIds.CompareContents,
        MenuCommandIds.CompareContentsInternal,
        MenuCommandIds.SynchronizeDirectories,
        MenuCommandIds.MultiRename,
        MenuCommandIds.Pack,
        MenuCommandIds.Extract,
        MenuCommandIds.TestArchives,
        MenuCommandIds.OpenSelfExtractingArchive,
        MenuCommandIds.SplitFile,
        MenuCommandIds.CombineFiles,
        MenuCommandIds.EncodeFile,
        MenuCommandIds.DecodeFile,
        MenuCommandIds.CreateChecksums,
        MenuCommandIds.VerifyChecksums,
        MenuCommandIds.PrintDirectory,
        MenuCommandIds.PrintDirectoryRecursive,
        MenuCommandIds.PrintFile,
        MenuCommandIds.View,
        MenuCommandIds.Copy,
        MenuCommandIds.CopySamePanel,
        MenuCommandIds.Move,
        MenuCommandIds.SelectGroup,
        MenuCommandIds.UnselectGroup,
        MenuCommandIds.CompareDirectories,
        MenuCommandIds.MarkNewerDifferent,
        MenuCommandIds.DirectoryTree,
        MenuCommandIds.SearchSeparateProcess,
        MenuCommandIds.SystemInformation,
        MenuCommandIds.VolumeInformation,
        MenuCommandIds.BranchView,
        MenuCommandIds.BackgroundTransferManager,
        MenuCommandIds.SwapPanels,
        MenuCommandIds.DirectoryHotlist,
        MenuCommandIds.EditComments,
        MenuCommandIds.NetworkConnections,
        MenuCommandIds.UnmapNetworkDrive,
        MenuCommandIds.ShareDirectory,
        MenuCommandIds.UnshareDirectory,
        MenuCommandIds.ConnectFtp,
        MenuCommandIds.NewFtpConnection,
        MenuCommandIds.ToggleFtpHiddenFiles,
        MenuCommandIds.FtpDownloadFromList,
        MenuCommandIds.MapNetworkDrive,
        MenuCommandIds.BriefView,
        MenuCommandIds.SeparateTree,
        MenuCommandIds.QuickView,
        MenuCommandIds.ThumbnailsView,
        MenuCommandIds.CustomColumns,
        MenuCommandIds.CustomViewModes,
        MenuCommandIds.ShowPrograms,
        MenuCommandIds.CustomFilter,
        MenuCommandIds.SortName,
        MenuCommandIds.SortExtension,
        MenuCommandIds.ConfigureButtonBar,
        MenuCommandIds.ConfigureMainMenu,
        MenuCommandIds.EditSettingsFiles,
        MenuCommandIds.SaveSettings,
        MenuCommandIds.Settings,
        MenuCommandIds.ConfigureHotkeys,
        MenuCommandIds.ConfigurePlugins,
        MenuCommandIds.RunUserCommand,
        MenuCommandIds.EditStartMenu,
        MenuCommandIds.ChangeStartMenu,
        MenuCommandIds.Help,
        MenuCommandIds.KeyboardShortcuts,
        MenuCommandIds.License
    };

    private static readonly HashSet<string> MissingIds = new(StringComparer.OrdinalIgnoreCase)
    {
        MenuCommandIds.AssociateWindows,
        MenuCommandIds.ArchiveSettings,
        MenuCommandIds.ShowAdminShares,
        MenuCommandIds.PortConnection,
        MenuCommandIds.SendEmail,
        MenuCommandIds.TreeView
    };

    public static MenuImplementationStatus GetStatus(string commandId)
    {
        if (string.IsNullOrWhiteSpace(commandId))
        {
            return MenuImplementationStatus.Full;
        }

        if (MissingIds.Contains(commandId))
        {
            return MenuImplementationStatus.Missing;
        }

        return PartialIds.Contains(commandId) ? MenuImplementationStatus.Partial : MenuImplementationStatus.Full;
    }

    public static bool IsVisible(MenuImplementationStatus status, MenuImplementationFilter filter) =>
        filter switch
        {
            MenuImplementationFilter.All => true,
            MenuImplementationFilter.IncludePartial => status != MenuImplementationStatus.Missing,
            _ => status == MenuImplementationStatus.Full
        };

    public static string GetPrefix(MenuImplementationStatus status) =>
        status switch
        {
            MenuImplementationStatus.Partial => "* ",
            MenuImplementationStatus.Missing => "** ",
            _ => string.Empty
        };
}
