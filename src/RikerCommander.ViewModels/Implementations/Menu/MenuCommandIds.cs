using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;

namespace RikerCommander.ViewModels.Implementations.Menu;

/// <summary>
/// Stable identifiers used by the main menu. Keeping identifiers separate from
/// localized headers makes the command surface reusable by keyboard shortcuts
/// and a future user-configurable menu.
/// </summary>
public static class MenuCommandIds
{
    private static readonly HashSet<string> KnownIds = typeof(MenuCommandIds)
        .GetFields(BindingFlags.Public | BindingFlags.Static)
        .Where(field => field.IsLiteral && !field.IsInitOnly && field.FieldType == typeof(string))
        .Select(field => (string)field.GetRawConstantValue())
        .ToHashSet(StringComparer.OrdinalIgnoreCase);

    public static bool IsKnown(string commandId) =>
        !string.IsNullOrWhiteSpace(commandId) && KnownIds.Contains(commandId);

    public const string ShowProperties = nameof(ShowProperties);
    public const string CalculateOccupiedSpace = nameof(CalculateOccupiedSpace);
    public const string ShowOccupiedSpace = nameof(ShowOccupiedSpace);
    public const string OpenWith = nameof(OpenWith);
    public const string FindFiles = nameof(FindFiles);
    public const string MultiRename = nameof(MultiRename);
    public const string Pack = nameof(Pack);
    public const string Extract = nameof(Extract);
    public const string CreateChecksums = nameof(CreateChecksums);
    public const string VerifyChecksums = nameof(VerifyChecksums);
    public const string View = nameof(View);
    public const string Edit = nameof(Edit);
    public const string Copy = nameof(Copy);
    public const string Move = nameof(Move);
    public const string RenameDialog = nameof(RenameDialog);
    public const string RenameInline = nameof(RenameInline);
    public const string NewDirectory = nameof(NewDirectory);
    public const string Delete = nameof(Delete);
    public const string CopyClipboard = nameof(CopyClipboard);
    public const string CutClipboard = nameof(CutClipboard);
    public const string PasteClipboard = nameof(PasteClipboard);
    public const string SelectAll = nameof(SelectAll);
    public const string UnselectAll = nameof(UnselectAll);
    public const string InvertSelection = nameof(InvertSelection);
    public const string InvertSelectionWithDirectories = nameof(InvertSelectionWithDirectories);
    public const string SelectByExtension = nameof(SelectByExtension);
    public const string SaveSelection = nameof(SaveSelection);
    public const string RestoreSelection = nameof(RestoreSelection);
    public const string SaveSelectionToFile = nameof(SaveSelectionToFile);
    public const string LoadSelectionFromFile = nameof(LoadSelectionFromFile);
    public const string CopySelectedNames = nameof(CopySelectedNames);
    public const string OpenTerminal = nameof(OpenTerminal);
    public const string BranchView = nameof(BranchView);
    public const string GoBack = nameof(GoBack);
    public const string GoForward = nameof(GoForward);
    public const string GoParent = nameof(GoParent);
    public const string GoRoot = nameof(GoRoot);
    public const string SwapPanels = nameof(SwapPanels);
    public const string EqualizePanels = nameof(EqualizePanels);
    public const string ShowAllFiles = nameof(ShowAllFiles);
    public const string CustomFilter = nameof(CustomFilter);
    public const string SortName = nameof(SortName);
    public const string SortExtension = nameof(SortExtension);
    public const string SortSize = nameof(SortSize);
    public const string SortDate = nameof(SortDate);
    public const string ReverseSort = nameof(ReverseSort);
    public const string Refresh = nameof(Refresh);
    public const string Settings = nameof(Settings);
    public const string Help = nameof(Help);
    public const string KeyboardShortcuts = nameof(KeyboardShortcuts);
    public const string License = nameof(License);
    public const string NotYetImplemented = nameof(NotYetImplemented);
    public const string CopyName = nameof(CopyName);
    public const string CopyFullPath = nameof(CopyFullPath);
    public const string CopyNetworkPath = nameof(CopyNetworkPath);
    public const string CopyNameColumns = nameof(CopyNameColumns);
    public const string CopyFullPathColumns = nameof(CopyFullPathColumns);
    public const string CopyNetworkPathColumns = nameof(CopyNetworkPathColumns);
    public const string SaveNameColumns = nameof(SaveNameColumns);
    public const string CopySourcePath = nameof(CopySourcePath);
    public const string CopyTargetPath = nameof(CopyTargetPath);

    // Iteration 13: additional Total Commander-compatible operations.
    public const string ChangeAttributes = nameof(ChangeAttributes);
    public const string AssociateWindows = nameof(AssociateWindows);
    public const string CompareContents = nameof(CompareContents);
    public const string CompareContentsInternal = nameof(CompareContentsInternal);
    public const string TestArchives = nameof(TestArchives);
    public const string ArchiveSettings = nameof(ArchiveSettings);
    public const string SplitFile = nameof(SplitFile);
    public const string CombineFiles = nameof(CombineFiles);
    public const string EncodeFile = nameof(EncodeFile);
    public const string DecodeFile = nameof(DecodeFile);
    public const string PrintDirectory = nameof(PrintDirectory);
    public const string PrintDirectoryRecursive = nameof(PrintDirectoryRecursive);
    public const string PrintFile = nameof(PrintFile);
    public const string CopySamePanel = nameof(CopySamePanel);
    public const string SelectGroup = nameof(SelectGroup);
    public const string UnselectGroup = nameof(UnselectGroup);
    public const string SelectGroupWithDirectories = nameof(SelectGroupWithDirectories);
    public const string UnselectGroupFilesOnly = nameof(UnselectGroupFilesOnly);
    public const string CompareDirectories = nameof(CompareDirectories);
    public const string MarkNewerDifferent = nameof(MarkNewerDifferent);
    public const string DirectoryTree = nameof(DirectoryTree);
    public const string SystemInformation = nameof(SystemInformation);
    public const string VolumeInformation = nameof(VolumeInformation);
    public const string DirectoryHotlist = nameof(DirectoryHotlist);
    public const string EditComments = nameof(EditComments);
    public const string FindDuplicateFiles = nameof(FindDuplicateFiles);
    public const string NetworkConnections = nameof(NetworkConnections);
    public const string SendEmail = nameof(SendEmail);
    public const string QuickView = nameof(QuickView);
    public const string ShowPrograms = nameof(ShowPrograms);
    public const string ShowV5Preset = nameof(ShowV5Preset);
    public const string OpenDesktopFolder = nameof(OpenDesktopFolder);
    public const string NewFolderTab = nameof(NewFolderTab);

    // Iteration 14: synchronization, SFX, network administration and user commands.
    public const string SynchronizeDirectories = nameof(SynchronizeDirectories);
    public const string OpenSelfExtractingArchive = nameof(OpenSelfExtractingArchive);
    public const string ConnectFtp = nameof(ConnectFtp);
    public const string NewFtpConnection = nameof(NewFtpConnection);
    public const string MapNetworkDrive = nameof(MapNetworkDrive);
    public const string UnmapNetworkDrive = nameof(UnmapNetworkDrive);
    public const string ShareDirectory = nameof(ShareDirectory);
    public const string UnshareDirectory = nameof(UnshareDirectory);
    public const string SortUnsorted = nameof(SortUnsorted);
    public const string RunUserCommand = nameof(RunUserCommand);
    public const string EditStartMenu = nameof(EditStartMenu);
    public const string ChangeStartMenu = nameof(ChangeStartMenu);

    // Iteration 15: complete the remaining visible menu surface.
    public const string DisconnectFtp = nameof(DisconnectFtp);
    public const string ToggleFtpHiddenFiles = nameof(ToggleFtpHiddenFiles);
    public const string BriefView = nameof(BriefView);
    public const string FullView = nameof(FullView);
    public const string CommentsView = nameof(CommentsView);
    public const string TreeView = nameof(TreeView);
    public const string ThumbnailsView = nameof(ThumbnailsView);
    public const string CustomColumns = nameof(CustomColumns);
    public const string CustomViewModes = nameof(CustomViewModes);
    public const string ConfigureButtonBar = nameof(ConfigureButtonBar);
    public const string ConfigureMainMenu = nameof(ConfigureMainMenu);
    public const string EditSettingsFiles = nameof(EditSettingsFiles);
    public const string SavePosition = nameof(SavePosition);
    public const string SaveSettings = nameof(SaveSettings);
    public const string ConfigureHotkeys = nameof(ConfigureHotkeys);
    public const string ConfigureInternalAssociations = nameof(ConfigureInternalAssociations);
    public const string ConfigurePlugins = nameof(ConfigurePlugins);

    // Iteration 20: close the remaining screenshot-menu gaps.
    public const string SearchSeparateProcess = nameof(SearchSeparateProcess);
    public const string ShowAdminShares = nameof(ShowAdminShares);
    public const string FtpDownloadFromList = nameof(FtpDownloadFromList);
    public const string PortConnection = nameof(PortConnection);
    public const string SeparateTree = nameof(SeparateTree);
    public const string VerticalArrangement = nameof(VerticalArrangement);
    public const string SizeTree = nameof(SizeTree);
    public const string ZoomIn = nameof(ZoomIn);
    public const string ZoomOut = nameof(ZoomOut);
    public const string ResetZoom = nameof(ResetZoom);
    public const string ShowSelectedFilesOnly = nameof(ShowSelectedFilesOnly);

    // Iteration 23: live transfer manager surface from the Commands screenshot.
    public const string BackgroundTransferManager = nameof(BackgroundTransferManager);
}
