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
/// Remaining Total Commander parity gaps, mapped from
/// docs/TOTAL_COMMANDER_FULL_IMPLEMENTATION_TRACKER.md and the menu tracker's row limitations.
/// A working product-scoped substitute can still be partial for Total Commander parity.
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
        MenuCommandIds.SearchSeparateProcess,
        MenuCommandIds.CompareContents,
        MenuCommandIds.CompareContentsInternal,
        MenuCommandIds.SynchronizeDirectories,
        MenuCommandIds.MultiRename,
        MenuCommandIds.Pack,
        MenuCommandIds.Extract,
        MenuCommandIds.TestArchives,
        MenuCommandIds.OpenSelfExtractingArchive,
        MenuCommandIds.ArchiveSettings,
        MenuCommandIds.DecodeFile,
        MenuCommandIds.PrintDirectory,
        MenuCommandIds.PrintDirectoryRecursive,
        MenuCommandIds.View,
        MenuCommandIds.Copy,
        MenuCommandIds.CopySamePanel,
        MenuCommandIds.Move,
        MenuCommandIds.NewDirectory,
        MenuCommandIds.Delete,
        MenuCommandIds.PasteClipboard,
        MenuCommandIds.SelectGroup,
        MenuCommandIds.UnselectGroup,
        MenuCommandIds.SelectGroupWithDirectories,
        MenuCommandIds.UnselectGroupFilesOnly,
        MenuCommandIds.CompareDirectories,
        MenuCommandIds.MarkNewerDifferent,
        MenuCommandIds.BranchView,
        MenuCommandIds.BackgroundTransferManager,
        MenuCommandIds.SwapPanels,
        MenuCommandIds.EqualizePanels,
        MenuCommandIds.DirectoryHotlist,
        MenuCommandIds.EditComments,
        MenuCommandIds.FindDuplicateFiles,
        MenuCommandIds.NetworkConnections,
        MenuCommandIds.ShareDirectory,
        MenuCommandIds.UnshareDirectory,
        MenuCommandIds.ShowAdminShares,
        MenuCommandIds.ConnectFtp,
        MenuCommandIds.NewFtpConnection,
        MenuCommandIds.ToggleFtpHiddenFiles,
        MenuCommandIds.FtpDownloadFromList,
        MenuCommandIds.PortConnection,
        MenuCommandIds.MapNetworkDrive,
        MenuCommandIds.UnmapNetworkDrive,
        MenuCommandIds.DirectoryTree,
        MenuCommandIds.TreeView,
        MenuCommandIds.SeparateTree,
        MenuCommandIds.QuickView,
        MenuCommandIds.ThumbnailsView,
        MenuCommandIds.CustomColumns,
        MenuCommandIds.CustomViewModes,
        MenuCommandIds.CustomFilter,
        MenuCommandIds.Settings,
        MenuCommandIds.ConfigureButtonBar,
        MenuCommandIds.ConfigureMainMenu,
        MenuCommandIds.EditSettingsFiles,
        MenuCommandIds.SaveSettings,
        MenuCommandIds.ConfigureHotkeys,
        MenuCommandIds.ConfigurePlugins,
        MenuCommandIds.RunUserCommand,
        MenuCommandIds.EditStartMenu,
        MenuCommandIds.ChangeStartMenu,
        MenuCommandIds.Help,
        MenuCommandIds.KeyboardShortcuts
    };

    private static readonly HashSet<string> MissingIds = new(StringComparer.OrdinalIgnoreCase);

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
