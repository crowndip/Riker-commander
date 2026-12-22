using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows.Input;
using RikerCommander.Avalonia.Interfaces;
using RikerCommander.Avalonia.Models;
using RikerCommander.Services.Abstractions;
using RikerCommander.Services.Abstractions.Archive;
using RikerCommander.Services.Abstractions.Models.Enums;
using RikerCommander.Services.Abstractions.Operations;
using RikerCommander.ViewModels.Configuration;
using RikerCommander.ViewModels.Implementations.Dialogs;
using RikerCommander.ViewModels.Implementations.Dialogs.Models;
using RikerCommander.ViewModels.Implementations.Dialogs.NavigationParameters;
using RikerCommander.ViewModels.Implementations.Dialogs.Results;
using RikerCommander.ViewModels.Implementations.MainWindow;
using RikerCommander.ViewModels.Interfaces.MainWindow.FilePanels;
using RikerCommander.ViewModels.Interfaces.MainWindow.FilePanels.Nodes;
using RikerCommander.ViewModels.Interfaces.MainWindow.Operations;
using RikerCommander.ViewModels.Interfaces.Menu;
using RikerCommander.ViewModels.Services.Implementations;
using RikerCommander.ViewModels.Services.Interfaces;
using ReactiveUI.Binding.Reactive;
using ReactiveUI.Reactive;

namespace RikerCommander.ViewModels.Implementations.Menu;

public class MenuViewModel : ViewModelBase, IMenuViewModel
{
    private const string DefaultRepositoryUrl = "https://github.com/crowndip/Riker-commander";
    private const string GnuGeneralPublicLicenseUrl = "https://www.gnu.org/licenses/gpl-3.0.html";
    private const string ButtonBarTemplate =
        "# RikerCommander button bar. One label|command entry per line.\n" +
        "# Commands run in the active directory with CAM_DIR exported.\n" +
        "# Buttons are loaded when RikerCommander next starts.\n" +
        "# Example: List directory|echo $CAM_DIR\n";
    private const string MainMenuTemplate =
        "# RikerCommander main-menu visibility overrides. One command-id|visible entry per line.\n" +
        "# Stable command identifiers are defined in MenuCommandIds.cs.\n" +
        "# Visibility overrides are loaded when RikerCommander next starts.\n" +
        "# Example: CompareContents|true\n";
    private const string HotkeysTemplate =
        "# RikerCommander hotkeys. One Avalonia gesture|command-id entry per line.\n" +
        "# Applied when RikerCommander next starts; custom gestures override built-in gestures.\n" +
        "# Example: Ctrl+Alt+C|CompareContents\n";
    private const string AssociationsTemplate =
        "# RikerCommander internal associations. One wildcard|executable[|arguments] entry per line.\n" +
        "# Arguments are separated by ';' and support {file}, {name}, and {directory}.\n" +
        "# With no arguments configured, the selected file is passed as the only argument.\n" +
        "# Example: *.log|notepad.exe|--open;{file}\n";
    private const string PluginsTemplate = QuickViewProviderRegistry.Header;

    private readonly IDialogService _dialogService;
    private readonly IFilesOperationsMediator _filesOperationsMediator;
    private readonly ITopOperationsViewModel _topOperationsViewModel;
    private readonly IClipboardService _clipboardService;
    private readonly ISystemDialogService _systemDialogService;
    private readonly IResourceOpeningService _resourceOpeningService;
    private readonly IFavouriteDirectoriesService _favouriteDirectoriesService;
    private readonly IArchiveService _archiveService;
    private readonly IWindowPositionService _windowPositionService;
    private readonly IPathService _pathService;
    private readonly IOperationsService _operationsService;
    private readonly Microsoft.Extensions.Logging.ILogger _logger;
    private readonly IShellOpenWithService _shellOpenWithService;
    private readonly IEmailComposerService _emailComposerService;
    private readonly string _repositoryUrl;
    private Uri _activeFtpUri;
    private NetworkCredential _activeFtpCredential;
    private string _activeFtpHostKeyFingerprint;
    private bool _showFtpHiddenFiles;

    public ICommand ExitCommand { get; }
    public ICommand AboutCommand { get; }
    public ICommand OpenSettingsCommand { get; }
    public ICommand MenuCommand { get; }

    // Kept for unit tests and design-time construction.
    public MenuViewModel(IApplicationCloser applicationCloser, IDialogService dialogService)
        : this(applicationCloser, dialogService, null, null, null, null, null, null, null, null)
    {
    }

    public MenuViewModel(
        IApplicationCloser applicationCloser,
        IDialogService dialogService,
        IFilesOperationsMediator filesOperationsMediator,
        ITopOperationsViewModel topOperationsViewModel,
        IClipboardService clipboardService,
        ISystemDialogService systemDialogService,
        IResourceOpeningService resourceOpeningService,
        AboutDialogConfiguration aboutDialogConfiguration,
        IFavouriteDirectoriesService favouriteDirectoriesService,
        IArchiveService archiveService,
        IWindowPositionService windowPositionService = null,
        IPathService pathService = null,
        Microsoft.Extensions.Logging.ILogger logger = null,
        IOperationsService operationsService = null,
        IShellOpenWithService shellOpenWithService = null,
        IEmailComposerService emailComposerService = null)
    {
        _operationsService = operationsService;
        _windowPositionService = windowPositionService;
        _pathService = pathService;
        _logger = logger;
        _shellOpenWithService = shellOpenWithService;
        _emailComposerService = emailComposerService;
        _dialogService = dialogService;
        _filesOperationsMediator = filesOperationsMediator;
        _topOperationsViewModel = topOperationsViewModel;
        _clipboardService = clipboardService;
        _systemDialogService = systemDialogService;
        _resourceOpeningService = resourceOpeningService;
        _favouriteDirectoriesService = favouriteDirectoriesService;
        _archiveService = archiveService;
        _repositoryUrl = aboutDialogConfiguration?.RepositoryUrl ?? DefaultRepositoryUrl;

        ExitCommand = ReactiveCommand.Create(applicationCloser.CloseApp);
        AboutCommand = ReactiveCommand.CreateFromTask(ShowAboutDialogAsync);
        OpenSettingsCommand = ReactiveCommand.CreateFromTask(ShowSettingsDialogAsync);
        MenuCommand = ReactiveCommand.CreateFromTask<string>(ExecuteMenuCommandAsync);
    }

    private IFilesPanelViewModel ActivePanel => _filesOperationsMediator?.ActiveFilesPanelViewModel;
    private IFilesPanelViewModel InactivePanel => _filesOperationsMediator?.InactiveFilesPanelViewModel;

    private async Task ExecuteMenuCommandAsync(string commandId)
    {
        if (await TryExecuteRemoteCommandAsync(commandId))
        {
            return;
        }

        switch (commandId)
        {
            case MenuCommandIds.ShowProperties:
                foreach (var node in GetSelectedOrCurrentNodes())
                {
                    Execute(node.ShowPropertiesCommand);
                }
                break;
            case MenuCommandIds.CalculateOccupiedSpace:
                await CalculateOccupiedSpaceAsync(false);
                break;
            case MenuCommandIds.ShowOccupiedSpace:
                await CalculateOccupiedSpaceAsync(true);
                break;
            case MenuCommandIds.OpenWith:
                await OpenWithInternalAssociationAsync();
                break;
            case MenuCommandIds.FindFiles:
                await FileSearchWorkflow.RunAsync(_filesOperationsMediator, _dialogService);
                break;
            case MenuCommandIds.CustomFilter:
                await SetCustomFilterAsync();
                break;
            case MenuCommandIds.SearchSeparateProcess:
                await SearchInSeparateProcessAsync();
                break;
            case MenuCommandIds.MultiRename:
                Execute(ActivePanel?.MultiRenameCommand);
                break;
            case MenuCommandIds.Pack:
                Execute(_topOperationsViewModel?.PackCommand);
                break;
            case MenuCommandIds.Extract:
                Execute(_topOperationsViewModel?.ExtractCommand);
                break;
            case MenuCommandIds.CreateChecksums:
                await ShowChecksumDialogAsync(verificationMode: false);
                break;
            case MenuCommandIds.VerifyChecksums:
                await ShowChecksumDialogAsync(verificationMode: true);
                break;
            case MenuCommandIds.View:
                Execute(ActivePanel?.ViewFileCommand);
                break;
            case MenuCommandIds.Edit:
                Execute(ActivePanel?.OperationsViewModel.OpenInDefaultEditorCommand);
                break;
            case MenuCommandIds.Copy:
                Execute(ActivePanel?.OperationsViewModel.CopyCommand);
                break;
            case MenuCommandIds.Move:
                Execute(ActivePanel?.OperationsViewModel.MoveCommand);
                break;
            case MenuCommandIds.RenameDialog:
                Execute(GetCurrentNode()?.RenameInDialogCommand);
                break;
            case MenuCommandIds.RenameInline:
                StartInlineRename();
                break;
            case MenuCommandIds.NewDirectory:
                Execute(ActivePanel?.OperationsViewModel.CreateNewDirectoryCommand);
                break;
            case MenuCommandIds.Delete:
                Execute(ActivePanel?.OperationsViewModel.MoveToTrashCommand);
                break;
            case MenuCommandIds.CopyClipboard:
                Execute(ActivePanel?.ClipboardOperationsViewModel.CopyToClipboardCommand);
                break;
            case MenuCommandIds.CutClipboard:
                Execute(ActivePanel?.ClipboardOperationsViewModel.CutToClipboardCommand);
                break;
            case MenuCommandIds.PasteClipboard:
                Execute(ActivePanel?.ClipboardOperationsViewModel.PasteFromClipboardCommand);
                break;
            case MenuCommandIds.SelectAll:
                Execute(ActivePanel?.SelectAllCommand);
                break;
            case MenuCommandIds.UnselectAll:
                Execute(ActivePanel?.UnselectAllCommand);
                break;
            case MenuCommandIds.InvertSelection:
                Execute(ActivePanel?.InvertSelectionCommand);
                break;
            case MenuCommandIds.InvertSelectionWithDirectories:
                ActivePanel?.InvertSelection(includeDirectories: true);
                break;
            case MenuCommandIds.SelectByExtension:
                Execute(ActivePanel?.SelectByExtensionCommand);
                break;
            case MenuCommandIds.SaveSelection:
                Execute(ActivePanel?.SaveSelectionCommand);
                break;
            case MenuCommandIds.RestoreSelection:
                Execute(ActivePanel?.RestoreSelectionCommand);
                break;
            case MenuCommandIds.SaveSelectionToFile:
                await SaveSelectionToFileAsync();
                break;
            case MenuCommandIds.LoadSelectionFromFile:
                await LoadSelectionFromFileAsync();
                break;
            case MenuCommandIds.CopySelectedNames:
            case MenuCommandIds.CopyName:
                await CopyNamesAsync(false, false);
                break;
            case MenuCommandIds.CopyFullPath:
                await CopyNamesAsync(true, false);
                break;
            case MenuCommandIds.CopyNetworkPath:
                await CopyNamesAsync(true, false, true);
                break;
            case MenuCommandIds.CopyNameColumns:
                await CopyNamesAsync(false, true);
                break;
            case MenuCommandIds.CopyFullPathColumns:
                await CopyNamesAsync(true, true);
                break;
            case MenuCommandIds.CopyNetworkPathColumns:
                await CopyNamesAsync(true, true, true);
                break;
            case MenuCommandIds.SaveNameColumns:
                await SaveNamesAsync();
                break;
            case MenuCommandIds.CopySourcePath:
                await SetClipboardTextAsync(ActivePanel?.CurrentDirectory);
                break;
            case MenuCommandIds.CopyTargetPath:
                await SetClipboardTextAsync(InactivePanel?.CurrentDirectory);
                break;
            case MenuCommandIds.OpenTerminal:
                Execute(_topOperationsViewModel?.OpenTerminalCommand);
                break;
            case MenuCommandIds.BranchView:
                Execute(ActivePanel?.ToggleBranchViewCommand);
                break;
            case MenuCommandIds.GoBack:
                Execute(ActivePanel?.TabsListViewModel.SelectedTab.GoToPreviousDirectoryCommand);
                break;
            case MenuCommandIds.GoForward:
                Execute(ActivePanel?.TabsListViewModel.SelectedTab.GoToNextDirectoryCommand);
                break;
            case MenuCommandIds.GoParent:
                Execute(ActivePanel?.GoToParentDirectoryCommand);
                break;
            case MenuCommandIds.GoRoot:
                Execute(ActivePanel?.GoToRootDirectoryCommand);
                break;
            case MenuCommandIds.SwapPanels:
                SwapPanelDirectories();
                break;
            case MenuCommandIds.EqualizePanels:
                EqualizePanels();
                break;
            case MenuCommandIds.ShowAllFiles:
                Execute(ActivePanel?.ShowAllFilesCommand);
                break;
            case MenuCommandIds.ShowSelectedFilesOnly:
                Execute(ActivePanel?.ShowSelectedFilesOnlyCommand);
                break;
            case MenuCommandIds.SortName:
                Sort(SortingMode.Name);
                break;
            case MenuCommandIds.SortExtension:
                Sort(SortingMode.Extension);
                break;
            case MenuCommandIds.SortSize:
                Sort(SortingMode.Size);
                break;
            case MenuCommandIds.SortDate:
                Sort(SortingMode.Date);
                break;
            case MenuCommandIds.ReverseSort:
                Execute(ActivePanel?.ReverseSortOrderCommand);
                break;
            case MenuCommandIds.Refresh:
                Execute(ActivePanel?.RefreshCommand);
                break;
            case MenuCommandIds.Settings:
                await ShowSettingsDialogAsync();
                break;
            case MenuCommandIds.Help:
                OpenUrl(_repositoryUrl);
                break;
            case MenuCommandIds.KeyboardShortcuts:
                await ShowKeyboardShortcutsAsync();
                break;
            case MenuCommandIds.License:
                OpenUrl(GnuGeneralPublicLicenseUrl);
                break;
            case MenuCommandIds.NotYetImplemented:
                await _dialogService.ShowDialogAsync(nameof(MissingFeaturesDialogViewModel));
                break;
            case MenuCommandIds.ChangeAttributes:
                await ChangeAttributesAsync();
                break;
            case MenuCommandIds.AssociateWindows:
                await AssociateWithWindowsAsync();
                break;
            case MenuCommandIds.CompareContents:
            case MenuCommandIds.CompareContentsInternal:
                await CompareContentsAsync();
                break;
            case MenuCommandIds.TestArchives:
                await TestArchivesAsync();
                break;
            case MenuCommandIds.ArchiveSettings:
                await _dialogService.ShowDialogAsync<SettingsDialogNavigationParameter>(
                    nameof(SettingsDialogViewModel),
                    new SettingsDialogNavigationParameter(SettingsDialogNavigationParameter.ArchivePackerTabIndex));
                break;
            case MenuCommandIds.SplitFile:
                await SplitFileAsync();
                break;
            case MenuCommandIds.CombineFiles:
                await CombineFilesAsync();
                break;
            case MenuCommandIds.EncodeFile:
                await EncodeFileAsync();
                break;
            case MenuCommandIds.DecodeFile:
                await DecodeFileAsync();
                break;
            case MenuCommandIds.PrintDirectory:
                await PrintDirectoryAsync(false);
                break;
            case MenuCommandIds.PrintDirectoryRecursive:
                await PrintDirectoryAsync(true);
                break;
            case MenuCommandIds.PrintFile:
                await PrintCurrentFileAsync();
                break;
            case MenuCommandIds.CopySamePanel:
                await CopyWithinPanelAsync();
                break;
            case MenuCommandIds.SelectGroup:
                await SelectGroupAsync(true);
                break;
            case MenuCommandIds.UnselectGroup:
                await SelectGroupAsync(false);
                break;
            case MenuCommandIds.SelectGroupWithDirectories:
                await SelectGroupAsync(true, includeDirectories: true);
                break;
            case MenuCommandIds.UnselectGroupFilesOnly:
                await SelectGroupAsync(false, includeDirectories: false);
                break;
            case MenuCommandIds.CompareDirectories:
                await ComparePanelFilesAsync();
                break;
            case MenuCommandIds.MarkNewerDifferent:
                await MarkNewerFilesAsync();
                break;
            case MenuCommandIds.OpenDesktopFolder:
                OpenDesktopFolder();
                break;
            case MenuCommandIds.DirectoryTree:
                _filesOperationsMediator?.ToggleSeparateTree();
                break;
            case MenuCommandIds.SystemInformation:
                await ShowSystemInformationAsync();
                break;
            case MenuCommandIds.VolumeInformation:
                await ShowVolumeInformationAsync();
                break;
            case MenuCommandIds.DirectoryHotlist:
                await ShowDirectoryHotlistAsync();
                break;
            case MenuCommandIds.EditComments:
                await EditCommentsAsync();
                break;
            case MenuCommandIds.FindDuplicateFiles:
                await FindDuplicateFilesAsync();
                break;
            case MenuCommandIds.NetworkConnections:
                await OpenNetworkConnectionsAsync();
                break;
            case MenuCommandIds.SendEmail:
                await SendSelectedFilesByEmailAsync();
                break;
            case MenuCommandIds.QuickView:
                _filesOperationsMediator?.ToggleQuickView();
                break;
            case MenuCommandIds.ShowPrograms:
                Execute(ActivePanel?.ShowProgramsOnlyCommand);
                break;
            case MenuCommandIds.ShowV5Preset:
                ShowV5Preset();
                break;
            case MenuCommandIds.NewFolderTab:
                OpenCurrentDirectoryInNewTab();
                break;
            case MenuCommandIds.BackgroundTransferManager:
                _filesOperationsMediator?.ToggleTransferManager();
                break;
            case MenuCommandIds.SynchronizeDirectories:
                await SynchronizeDirectoriesAsync();
                break;
            case MenuCommandIds.OpenSelfExtractingArchive:
                await OpenSelfExtractingArchiveAsync();
                break;
            case MenuCommandIds.ConnectFtp:
                await ConnectFtpAsync();
                break;
            case MenuCommandIds.NewFtpConnection:
                await NewFtpConnectionAsync();
                break;
            case MenuCommandIds.MapNetworkDrive:
                await _dialogService.ShowDialogAsync(nameof(NetworkConnectionsDialogViewModel));
                break;
            case MenuCommandIds.UnmapNetworkDrive:
                await _dialogService.ShowDialogAsync(nameof(NetworkConnectionsDialogViewModel),
                    new NetworkConnectionsNavigationParameter(disconnectOnly: true));
                break;
            case MenuCommandIds.ShareDirectory:
                await ShareDirectoryAsync();
                break;
            case MenuCommandIds.UnshareDirectory:
                await UnshareDirectoryAsync();
                break;
            case MenuCommandIds.ShowAdminShares:
                await _dialogService.ShowDialogAsync(nameof(AdministrativeSharesDialogViewModel));
                break;
            case MenuCommandIds.FtpDownloadFromList:
                await DownloadFtpListAsync();
                break;
            case MenuCommandIds.PortConnection:
                await OpenPortConnectionAsync();
                break;
            case MenuCommandIds.SortUnsorted:
                Sort(SortingMode.None);
                break;
            case MenuCommandIds.RunUserCommand:
                await RunUserCommandAsync();
                break;
            case MenuCommandIds.EditStartMenu:
            case MenuCommandIds.ChangeStartMenu:
                await EditStartMenuAsync();
                break;
            case MenuCommandIds.DisconnectFtp:
                await DisconnectFtpAsync();
                break;
            case MenuCommandIds.ToggleFtpHiddenFiles:
                await ToggleFtpHiddenFilesAsync();
                break;
            case MenuCommandIds.BriefView:
                ActivePanel?.SetViewMode(PanelViewMode.Brief);
                break;
            case MenuCommandIds.FullView:
                ActivePanel?.SetViewMode(PanelViewMode.Full);
                break;
            case MenuCommandIds.CommentsView:
                ActivePanel?.SetViewMode(PanelViewMode.Comments);
                break;
            case MenuCommandIds.TreeView:
                _filesOperationsMediator?.ToggleSeparateTree();
                break;
            case MenuCommandIds.SizeTree:
                _filesOperationsMediator?.ToggleSizeTree();
                break;
            case MenuCommandIds.SeparateTree:
                _filesOperationsMediator?.ToggleSeparateTree();
                break;
            case MenuCommandIds.ThumbnailsView:
                ActivePanel?.SetViewMode(PanelViewMode.Thumbnails);
                break;
            case MenuCommandIds.CustomColumns:
                await ConfigureCustomColumnsAsync();
                break;
            case MenuCommandIds.CustomViewModes:
                await ShowCustomViewModesAsync();
                break;
            case MenuCommandIds.VerticalArrangement:
                _filesOperationsMediator?.TogglePanelOrientation();
                break;
            case MenuCommandIds.ZoomIn:
                ChangeZoom(ZoomStep);
                break;
            case MenuCommandIds.ZoomOut:
                ChangeZoom(-ZoomStep);
                break;
            case MenuCommandIds.ResetZoom:
                SetZoom(1.0);
                break;
            case MenuCommandIds.ConfigureButtonBar:
                OpenConfigurationEditor("button-bar.txt", ButtonBarTemplate);
                break;
            case MenuCommandIds.ConfigureMainMenu:
                OpenConfigurationEditor("main-menu.txt", MainMenuTemplate);
                break;
            case MenuCommandIds.EditSettingsFiles:
                await OpenSettingsFilesAsync();
                break;
            case MenuCommandIds.SavePosition:
                await SaveSessionStateAsync(true);
                break;
            case MenuCommandIds.SaveSettings:
                await SaveSessionStateAsync(false);
                break;
            case MenuCommandIds.ConfigureHotkeys:
                OpenConfigurationEditor("hotkeys.txt", HotkeysTemplate);
                break;
            case MenuCommandIds.ConfigureInternalAssociations:
                await ShowInternalAssociationsAsync();
                break;
            case MenuCommandIds.ConfigurePlugins:
                OpenConfigurationEditor("plugins.txt", PluginsTemplate);
                break;
        }
    }

    private async Task<bool> TryExecuteRemoteCommandAsync(string commandId)
    {
        var remote = _filesOperationsMediator?.RemotePanelViewModel;
        if (remote is null)
        {
            return false;
        }

        var remoteIsActive = ReferenceEquals(_filesOperationsMediator.RemotePanelOwner, ActivePanel);
        if (!remoteIsActive)
        {
            if (commandId == MenuCommandIds.CopyTargetPath)
            {
                await SetClipboardTextAsync(remote.CurrentLocation);
                return true;
            }
            if (commandId is MenuCommandIds.Copy or MenuCommandIds.Move or MenuCommandIds.SwapPanels or
                MenuCommandIds.EqualizePanels or MenuCommandIds.SynchronizeDirectories or
                MenuCommandIds.CompareDirectories or MenuCommandIds.MarkNewerDifferent or
                MenuCommandIds.CompareContents or MenuCommandIds.CompareContentsInternal)
            {
                throw new InvalidOperationException("This operation requires two local panes. Use the remote pane's upload/download controls for transfers.");
            }
            return false;
        }

        switch (commandId)
        {
            case MenuCommandIds.Copy:
                if (InactivePanel?.HasVirtualPanel == true)
                {
                    throw new InvalidOperationException("A remote download cannot target a read-only archive pane.");
                }
                Execute(remote.DownloadCommand);
                return true;
            case MenuCommandIds.NewDirectory:
                Execute(remote.CreateDirectoryCommand);
                return true;
            case MenuCommandIds.Delete:
                Execute(remote.DeleteCommand);
                return true;
            case MenuCommandIds.RenameInline:
            case MenuCommandIds.RenameDialog:
                Execute(remote.RenameCommand);
                return true;
            case MenuCommandIds.Refresh:
                Execute(remote.RefreshCommand);
                return true;
            case MenuCommandIds.GoParent:
                Execute(remote.ParentCommand);
                return true;
            case MenuCommandIds.CopySourcePath:
                await SetClipboardTextAsync(remote.CurrentLocation);
                return true;
            case MenuCommandIds.CopyTargetPath:
                await SetClipboardTextAsync(InactivePanel?.CurrentDirectory);
                return true;
            case MenuCommandIds.Help:
            case MenuCommandIds.KeyboardShortcuts:
            case MenuCommandIds.License:
            case MenuCommandIds.NotYetImplemented:
            case MenuCommandIds.Settings:
            case MenuCommandIds.ArchiveSettings:
            case MenuCommandIds.SystemInformation:
            case MenuCommandIds.BackgroundTransferManager:
            case MenuCommandIds.VerticalArrangement:
            case MenuCommandIds.SizeTree:
            case MenuCommandIds.ZoomIn:
            case MenuCommandIds.ZoomOut:
            case MenuCommandIds.ResetZoom:
            case MenuCommandIds.NetworkConnections:
            case MenuCommandIds.ConnectFtp:
            case MenuCommandIds.NewFtpConnection:
            case MenuCommandIds.DisconnectFtp:
            case MenuCommandIds.ToggleFtpHiddenFiles:
            case MenuCommandIds.FtpDownloadFromList:
            case MenuCommandIds.PortConnection:
            case MenuCommandIds.ConfigureButtonBar:
            case MenuCommandIds.ConfigureMainMenu:
            case MenuCommandIds.EditSettingsFiles:
            case MenuCommandIds.SavePosition:
            case MenuCommandIds.SaveSettings:
            case MenuCommandIds.ConfigureHotkeys:
            case MenuCommandIds.ConfigureInternalAssociations:
            case MenuCommandIds.ConfigurePlugins:
                return false;
            default:
                throw new InvalidOperationException($"'{commandId}' is not supported in the remote pane. No local files were changed.");
        }
    }

    private IFileSystemNodeViewModel GetCurrentNode() =>
        ActivePanel?.FocusedNode ?? ActivePanel?.SelectedFileSystemNodes.FirstOrDefault();

    private void StartInlineRename()
    {
        var node = GetCurrentNode();
        if (node is not null)
        {
            node.IsEditing = true;
        }
    }

    private void Sort(SortingMode sortingMode)
    {
        var command = ActivePanel?.SortFilesCommand;
        if (command?.CanExecute(sortingMode) == true)
        {
            command.Execute(sortingMode);
        }
    }

    private void SwapPanelDirectories()
    {
        if (ActivePanel is null || InactivePanel is null)
        {
            return;
        }

        var activeDirectory = ActivePanel.CurrentDirectory;
        ActivePanel.CurrentDirectory = InactivePanel.CurrentDirectory;
        InactivePanel.CurrentDirectory = activeDirectory;

        var activeMode = ActivePanel.ViewMode;
        var inactiveMode = InactivePanel.ViewMode;
        if (activeMode != inactiveMode && activeMode != PanelViewMode.Custom && inactiveMode != PanelViewMode.Custom)
        {
            ActivePanel.SetViewMode(inactiveMode);
            InactivePanel.SetViewMode(activeMode);
        }

        var activeSorting = ActivePanel.TabsListViewModel?.SelectedTab?.SortingViewModel;
        var inactiveSorting = InactivePanel.TabsListViewModel?.SelectedTab?.SortingViewModel;
        if (activeSorting is not null && inactiveSorting is not null)
        {
            var activeColumn = activeSorting.SortingColumn;
            var activeAscending = activeSorting.IsSortingByAscendingEnabled;
            activeSorting.SortingColumn = inactiveSorting.SortingColumn;
            inactiveSorting.SortingColumn = activeColumn;
            if (activeSorting.IsSortingByAscendingEnabled != inactiveSorting.IsSortingByAscendingEnabled)
            {
                activeSorting.ToggleSortingDirection();
                if (inactiveSorting.IsSortingByAscendingEnabled != activeAscending)
                {
                    inactiveSorting.ToggleSortingDirection();
                }
            }
        }
    }

    private void EqualizePanels()
    {
        if (ActivePanel is not null && InactivePanel is not null)
        {
            InactivePanel.CurrentDirectory = ActivePanel.CurrentDirectory;
        }
    }

    private async Task SearchInSeparateProcessAsync()
    {
        var executable = Environment.ProcessPath;
        if (string.IsNullOrWhiteSpace(executable) || !File.Exists(executable))
        {
            await OpenReportAsync("search-process", "Unable to locate the current Riker Commander executable.");
            return;
        }

        try
        {
            var startInfo = new ProcessStartInfo(executable)
            {
                UseShellExecute = false,
                WorkingDirectory = Directory.Exists(ActivePanel?.CurrentDirectory)
                    ? ActivePanel.CurrentDirectory
                    : AppContext.BaseDirectory
            };
            if (string.Equals(Path.GetFileNameWithoutExtension(executable), "dotnet", StringComparison.OrdinalIgnoreCase))
            {
                var entryAssembly = System.Reflection.Assembly.GetEntryAssembly()?.Location;
                if (!string.IsNullOrWhiteSpace(entryAssembly))
                {
                    startInfo.ArgumentList.Add(entryAssembly);
                }
            }
            startInfo.ArgumentList.Add("--new-instance");
            startInfo.ArgumentList.Add("--incognito");
            if (!string.IsNullOrWhiteSpace(ActivePanel?.CurrentDirectory))
            {
                startInfo.ArgumentList.Add("--path");
                startInfo.ArgumentList.Add(ActivePanel.CurrentDirectory);
            }
            startInfo.ArgumentList.Add("--search");
            Process.Start(startInfo);
        }
        catch (Exception exception)
        {
            await OpenReportAsync("search-process", $"Unable to start a separate RikerCommander search process.\n\n{exception.Message}");
        }
    }

    private async Task CopyNamesAsync(bool includePath, bool includeColumns, bool networkPath = false)
    {
        var text = BuildNamesText(includePath, includeColumns, networkPath);
        await SetClipboardTextAsync(text);
    }

    private async Task SaveNamesAsync()
    {
        if (_systemDialogService is null)
        {
            return;
        }

        var suggestedPath = Path.Combine(ActivePanel?.CurrentDirectory ?? string.Empty, "selection.txt");
        var destination = await _systemDialogService.GetFileAsync(suggestedPath);
        if (!string.IsNullOrWhiteSpace(destination))
        {
            await File.WriteAllTextAsync(destination, BuildNamesText(false, true));
        }
    }

    private async Task SaveSelectionToFileAsync()
    {
        if (_systemDialogService is null || ActivePanel is null)
        {
            return;
        }

        var paths = ActivePanel.SelectedFileSystemNodes
            .Where(node => node is not IDirectoryViewModel {IsParentDirectory: true})
            .Select(node => node.FullPath)
            .ToArray();
        if (paths.Length == 0)
        {
            return;
        }

        var suggestedPath = Path.Combine(ActivePanel.CurrentDirectory ?? string.Empty, "selection.txt");
        var destination = await _systemDialogService.GetFileAsync(suggestedPath);
        if (string.IsNullOrWhiteSpace(destination))
        {
            return;
        }

        try
        {
            await File.WriteAllTextAsync(destination, SelectionListCodec.Serialize(paths), new UTF8Encoding(false));
        }
        catch (Exception exception)
        {
            await OpenReportAsync("save-selection", $"Unable to save the selection to '{destination}'.\n\n{exception.Message}");
        }
    }

    private async Task LoadSelectionFromFileAsync()
    {
        var panel = ActivePanel;
        if (_systemDialogService is null || panel is null)
        {
            return;
        }

        var suggestedPath = Path.Combine(panel.CurrentDirectory ?? string.Empty, "selection.txt");
        var source = await _systemDialogService.OpenFileAsync(suggestedPath);
        if (string.IsNullOrWhiteSpace(source))
        {
            return;
        }

        try
        {
            var serialized = await File.ReadAllTextAsync(source);
            var paths = SelectionListCodec.Parse(serialized, panel.CurrentDirectory);
            panel.SetSelectedPaths(panel.FileSystemNodes
                .Where(node => paths.Contains(Path.GetFullPath(node.FullPath)))
                .Select(node => node.FullPath));
        }
        catch (Exception exception)
        {
            await OpenReportAsync("load-selection", $"Unable to load the selection from '{source}'.\n\n{exception.Message}");
        }
    }

    private string BuildNamesText(bool includePath, bool includeColumns, bool networkPath = false)
    {
        var nodes = GetSelectedOrCurrentNodes();
        var builder = new StringBuilder();
        foreach (var node in nodes)
        {
            var displayName = networkPath
                ? (_pathService ?? throw new InvalidOperationException("Network path resolution is unavailable."))
                    .GetNetworkPath(node.FullPath)
                : includePath ? node.FullPath : node.FullName;
            if (includeColumns)
            {
                var size = node switch
                {
                    IFileViewModel file => file.Size.ToString(CultureInfo.InvariantCulture),
                    IDirectoryViewModel directory => directory.CalculatedSize?.ToString(CultureInfo.InvariantCulture) ?? string.Empty,
                    _ => string.Empty
                };
                builder.Append(displayName);
                if (ActivePanel?.ShowExtensionColumn == true)
                {
                    builder.Append('\t').Append(Path.GetExtension(node.FullName).TrimStart('.'));
                }
                if (ActivePanel?.ShowSizeColumn == true)
                {
                    builder.Append('\t').Append(size);
                }
                if (ActivePanel?.ShowDateColumn == true)
                {
                    builder.Append('\t').Append(node.LastModifiedDateTime.ToString("yyyy-MM-dd HH:mm:ss"));
                }
                if (ActivePanel?.ShowCommentColumn == true)
                {
                    builder.Append('\t').Append(node.Comment ?? string.Empty);
                }
                foreach (var (visible, value) in new[]
                         {
                             (ActivePanel?.ShowCustomColumn1 == true, node.CustomColumn1),
                             (ActivePanel?.ShowCustomColumn2 == true, node.CustomColumn2),
                             (ActivePanel?.ShowCustomColumn3 == true, node.CustomColumn3),
                             (ActivePanel?.ShowCustomColumn4 == true, node.CustomColumn4)
                         })
                {
                    if (visible)
                    {
                        builder.Append('\t').Append(value ?? string.Empty);
                    }
                }
            }
            else
            {
                builder.Append(displayName);
            }

            builder.AppendLine();
        }

        return builder.ToString().TrimEnd('\r', '\n');
    }

    private Task SetClipboardTextAsync(string text) =>
        _clipboardService is null || string.IsNullOrEmpty(text)
            ? Task.CompletedTask
            : _clipboardService.SetTextAsync(text);

    private void OpenUrl(string url)
    {
        if (!string.IsNullOrWhiteSpace(url))
        {
            _resourceOpeningService?.Open(url);
        }
    }

    private IFileSystemNodeViewModel[] GetSelectedOrCurrentNodes()
    {
        if (ActivePanel?.SelectedFileSystemNodes?.Any() == true)
        {
            return ActivePanel.SelectedFileSystemNodes
                .Where(node => node is not IDirectoryViewModel {IsParentDirectory: true})
                .ToArray();
        }

        return GetCurrentNode() is { } node && node is not IDirectoryViewModel {IsParentDirectory: true}
            ? new[] {node}
            : Array.Empty<IFileSystemNodeViewModel>();
    }

    private string GetInactivePanelTransferSource()
    {
        var panel = InactivePanel;
        if (panel is null)
        {
            return null;
        }

        var selected = panel.SelectedFileSystemNodes?
            .FirstOrDefault(node => node is not IDirectoryViewModel {IsParentDirectory: true});
        var node = selected ?? (panel.CurrentNode is not IDirectoryViewModel {IsParentDirectory: true}
            ? panel.CurrentNode
            : null);
        return node?.FullPath;
    }

    private Task<string> PromptAsync(string title, string prompt, string initialValue = "") =>
        PromptCoreAsync(title, prompt, initialValue, allowEmpty: false);

    private Task<string> PromptAllowEmptyAsync(string title, string prompt, string initialValue) =>
        PromptCoreAsync(title, prompt, initialValue, allowEmpty: true);

    private async Task<string> PromptCoreAsync(string title, string prompt, string initialValue, bool allowEmpty)
    {
        if (_dialogService is null)
        {
            return null;
        }

        var parameter = new TextInputNavigationParameter(title, prompt, initialValue, allowEmpty: allowEmpty);
        var result = await _dialogService.ShowDialogAsync<TextInputDialogResult, TextInputNavigationParameter>(
            nameof(TextInputDialogViewModel), parameter);
        return result?.Text;
    }

    private async Task AssociateWithWindowsAsync()
    {
        var node = GetCurrentNode();
        if (node is null)
        {
            return;
        }

        if (_shellOpenWithService?.TryShowOpenWith(node.FullPath) == true)
        {
            return;
        }

        Execute(node.OpenWithCommand);
    }

    private async Task OpenWithInternalAssociationAsync()
    {
        var node = GetCurrentNode();
        if (node is null || !File.Exists(node.FullPath))
        {
            return;
        }

        var selectedFilePaths = GetSelectedOrCurrentNodes()
            .Select(selectedNode => selectedNode.FullPath)
            .Where(File.Exists)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();
        if (selectedFilePaths.Length == 0)
        {
            selectedFilePaths = new[] {node.FullPath};
        }

        var path = EnsureTextConfiguration("internal-associations.txt", AssociationsTemplate);
        InternalAssociationRule association;
        try
        {
            association = InternalAssociationConfiguration.Load(path)
                .FirstOrDefault(rule => FileNameMatches(rule.Pattern, node.FullName));
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or
                                           System.Security.SecurityException or ArgumentException or
                                           NotSupportedException)
        {
            await OpenReportAsync("internal-association",
                $"Unable to read the internal association configuration.\n\n{exception.Message}\n\nConfiguration: {path}");
            return;
        }

        if (association is null)
        {
            Execute(node.OpenWithCommand);
            return;
        }

        try
        {
            var executable = InternalAssociationConfiguration.ExpandCommanderPathMacros(
                association.Executable, AppContext.BaseDirectory);
            foreach (var arguments in InternalAssociationConfiguration.BuildArgumentSets(
                         association, node.FullPath, selectedFilePaths, AppContext.BaseDirectory))
            {
                var startInfo = new ProcessStartInfo(executable)
                {
                    UseShellExecute = false,
                    WorkingDirectory = Path.GetDirectoryName(node.FullPath) ?? AppContext.BaseDirectory
                };
                foreach (var argument in arguments)
                {
                    startInfo.ArgumentList.Add(argument);
                }

                Process.Start(startInfo);
            }
        }
        catch (Exception exception)
        {
            await OpenReportAsync("internal-association",
                $"Unable to open '{node.FullPath}' with '{association.Executable}'.\n\n{exception.Message}\n\nConfiguration: {path}");
        }
    }

    private static bool FileNameMatches(string wildcard, string fileName)
    {
        if (string.IsNullOrWhiteSpace(wildcard))
        {
            return false;
        }

        var pattern = wildcard.Trim() == "*.*" ? "*" : wildcard.Trim();
        return Regex.IsMatch(fileName,
            "^" + Regex.Escape(pattern).Replace(@"\*", ".*").Replace(@"\?", ".") + "$",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
    }

    private async Task ChangeAttributesAsync()
    {
        var nodes = GetSelectedOrCurrentNodes();
        if (nodes.Length == 0)
        {
            return;
        }

        var result = await _dialogService.ShowDialogAsync<ChangeAttributesDialogResult, ChangeAttributesNavigationParameter>(
            nameof(ChangeAttributesDialogViewModel),
            new ChangeAttributesNavigationParameter(nodes.Select(node => node.FullPath).ToArray()));
        if (result is null)
        {
            return;
        }

        Execute(ActivePanel?.RefreshCommand);
        await OpenReportAsync("attribute-change", result.Report);
    }

    private async Task CompareContentsAsync()
    {
        var files = GetComparisonFiles();
        if (files.Count < 2)
        {
            await OpenReportAsync("compare-content",
                "Select two files, or select one file with a same-named file in the opposite panel.");
            return;
        }

        try
        {
            var parameter = new ContentCompareNavigationParameter(files[0], files[1]);
            await _dialogService.ShowDialogAsync(nameof(ContentCompareDialogViewModel), parameter);
            Execute(ActivePanel?.RefreshCommand);
            Execute(InactivePanel?.RefreshCommand);
        }
        catch (Exception exception)
        {
            await OpenReportAsync("compare-content", $"Unable to compare the selected files.\n\n{exception.Message}");
        }
    }

    private List<string> GetComparisonFiles()
    {
        var files = GetSelectedOrCurrentNodes()
            .Select(node => node.FullPath)
            .Where(File.Exists)
            .Take(2)
            .ToList();
        if (files.Count == 1 && InactivePanel is not null)
        {
            var counterpart = Path.Combine(InactivePanel.CurrentDirectory, Path.GetFileName(files[0]));
            if (File.Exists(counterpart) && !string.Equals(counterpart, files[0], StringComparison.Ordinal))
            {
                files.Add(counterpart);
            }
        }

        return files;
    }

    private async Task TestArchivesAsync()
    {
        var archives = GetSelectedOrCurrentNodes()
            .Select(node => node.FullPath)
            .Where(File.Exists)
            .ToArray();
        var report = new StringBuilder("RikerCommander archive test\n");
        foreach (var archivePath in archives)
        {
            try
            {
                if (_archiveService?.CheckIfNodeIsArchive(archivePath) != true)
                {
                    report.AppendLine($"SKIPPED\t{archivePath}\tnot a supported archive type");
                    continue;
                }

                var result = await TestArchiveWithPasswordRetryAsync(archivePath);
                report.AppendLine(
                    $"OK\t{archivePath}\t{result.EntryCount} entries\t{result.FileCount} files\t{result.ExpandedBytes} expanded bytes");
            }
            catch (Exception exception)
            {
                report.AppendLine($"ERROR\t{archivePath}\t{exception.Message}");
            }
        }

        await OpenReportAsync("archive-test", report.ToString());
    }

    // Archives encrypted by another tool report via CryptographicException/"password" in the
    // failure message; RikerCommander cannot create such archives but can open and test ones
    // that already exist when given the correct password.
    private async Task<RikerCommander.Services.Abstractions.Models.Archive.ArchiveTestResult> TestArchiveWithPasswordRetryAsync(
        string archivePath)
    {
        try
        {
            return await _archiveService.TestAsync(archivePath);
        }
        catch (Exception exception) when (IsPasswordRelated(exception))
        {
            var password = await PromptAsync(
                "Encrypted archive",
                $"'{Path.GetFileName(archivePath)}' is password protected. Enter the password to test it:",
                string.Empty);
            if (string.IsNullOrEmpty(password))
            {
                throw;
            }

            return await _archiveService.TestAsync(archivePath, password);
        }
    }

    private static bool IsPasswordRelated(Exception exception) =>
        exception is System.Security.Cryptography.CryptographicException ||
        exception.Message?.Contains("password", StringComparison.OrdinalIgnoreCase) == true;

    private async Task SplitFileAsync()
    {
        var source = GetSelectedOrCurrentNodes().Select(node => node.FullPath).FirstOrDefault(File.Exists);
        if (source is null)
        {
            return;
        }

        var input = await PromptAsync(
            "Split file",
            "Part size (e.g. 700 KiB, 10 MiB, 1 GiB; presets: floppy, zip100, cd650, cd700; auto = free space of the target panel's drive):",
            "10 MiB");
        if (input is null)
        {
            return;
        }

        if (string.Equals(input.Trim(), "auto", StringComparison.OrdinalIgnoreCase))
        {
            var autoSize = GetAutomaticSplitPartSize(InactivePanel?.CurrentDirectory, source);
            if (autoSize <= 0)
            {
                await OpenReportAsync("split-file", "Unable to determine free space for automatic sizing; enter a part size instead.");
                return;
            }

            input = autoSize.ToString(CultureInfo.InvariantCulture);
        }

        if (!TryParseSplitPartSize(input, out var partSize))
        {
            await OpenReportAsync("split-file", "Enter a part size from 1 byte to 2048 MiB, using B, KB/KiB, MB/MiB, or GB/GiB, or choose floppy, zip100, cd650, or cd700.");
            return;
        }

        var sourceInfo = new FileInfo(source);
        var partCount = Math.Max(1L,
            sourceInfo.Length / partSize + (sourceInfo.Length % partSize == 0 ? 0 : 1));
        if (partCount > 999)
        {
            await OpenReportAsync("split-file", "The selected part size would require more than 999 parts; choose a larger size.");
            return;
        }

        var outputBasePath = await _systemDialogService.GetFileAsync(source);
        if (string.IsNullOrWhiteSpace(outputBasePath))
        {
            return;
        }

        outputBasePath = Path.GetFullPath(outputBasePath);
        var outputDirectory = Path.GetDirectoryName(outputBasePath);
        if (string.IsNullOrWhiteSpace(outputDirectory) || !Directory.Exists(outputDirectory))
        {
            await OpenReportAsync("split-file", "Choose an output file in an existing directory.");
            return;
        }

        var partPattern = new Regex(
            $"^{Regex.Escape(Path.GetFileName(outputBasePath))}\\.(\\d{{3}})$",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        var existingParts = Directory.EnumerateFileSystemEntries(outputDirectory)
            .Where(path => partPattern.IsMatch(Path.GetFileName(path)))
            .ToArray();
        var crcPath = outputBasePath + ".crc";
        if (existingParts.Length > 0 || File.Exists(crcPath))
        {
            var collisions = existingParts.Concat(File.Exists(crcPath) ? new[] {crcPath} : Array.Empty<string>());
            await OpenReportAsync("split-file",
                "Split was cancelled because numbered output parts or CRC metadata already exist:\n" + string.Join(Environment.NewLine, collisions));
            return;
        }

        var stagingDirectory = Path.Combine(outputDirectory, $".riker-split-{Guid.NewGuid():N}");
        var buffer = new byte[1024 * 1024];
        var report = new StringBuilder();
        var publishedParts = new List<string>();
        Directory.CreateDirectory(stagingDirectory);
        try
        {
            await using var sourceStream = File.OpenRead(source);
            for (var partNumber = 1; partNumber <= partCount; partNumber++)
            {
                var stagedPartPath = Path.Combine(stagingDirectory, $"{partNumber:000}");
                await using (var partStream = new FileStream(
                                 stagedPartPath, FileMode.CreateNew, FileAccess.Write, FileShare.None,
                                 buffer.Length, FileOptions.Asynchronous))
                {
                    long remaining = partSize;
                    while (remaining > 0)
                    {
                        var read = await sourceStream.ReadAsync(buffer, 0, (int)Math.Min(buffer.Length, remaining));
                        if (read == 0)
                        {
                            break;
                        }

                        await partStream.WriteAsync(buffer, 0, read);
                        remaining -= read;
                    }
                }

                var destination = $"{outputBasePath}.{partNumber:000}";
                File.Move(stagedPartPath, destination);
                publishedParts.Add(destination);
                report.AppendLine($"{destination}\t{new FileInfo(destination).Length} bytes");
            }
        }
        catch
        {
            foreach (var publishedPart in publishedParts)
            {
                File.Delete(publishedPart);
            }

            throw;
        }
        finally
        {
            if (Directory.Exists(stagingDirectory))
            {
                Directory.Delete(stagingDirectory, recursive: true);
            }
        }

        var crcInfo = new SplitCrcInfo(Path.GetFileName(source), sourceInfo.Length,
            await SplitCrcInfo.ComputeCrc32Async(source), checked((int)partCount));
        await File.WriteAllTextAsync(crcPath, crcInfo.Serialize());
        report.AppendLine($"{crcPath}\tcrc32={crcInfo.Crc32:X8}");
        Execute(ActivePanel?.RefreshCommand);
        await OpenReportAsync("split-file", report.ToString());
    }

    private static long GetAutomaticSplitPartSize(string targetDirectory, string source)
    {
        var reference = !string.IsNullOrWhiteSpace(targetDirectory) && Directory.Exists(targetDirectory)
            ? targetDirectory
            : source;
        try
        {
            var root = Path.GetPathRoot(Path.GetFullPath(reference));
            var free = string.IsNullOrEmpty(root) ? 0 : new DriveInfo(root).AvailableFreeSpace;
            return Math.Min(free, 2048L * 1024 * 1024);
        }
        catch (Exception exception) when (exception is IOException or ArgumentException or UnauthorizedAccessException)
        {
            return 0;
        }
    }

    private static bool TryParseSplitPartSize(string input, out long partSize)
    {
        partSize = 0;
        partSize = (input ?? string.Empty).Trim().ToUpperInvariant() switch
        {
            "FLOPPY" => 1_474_560,
            "ZIP100" => 100_000_000,
            "CD650" => 650_000_000,
            "CD700" => 700_000_000,
            _ => 0
        };
        if (partSize > 0)
        {
            return true;
        }

        var match = Regex.Match(input ?? string.Empty,
            @"^\s*(?<size>\d+(?:\.\d+)?)\s*(?<unit>B|K|KB|KIB|M|MB|MIB|G|GB|GIB)?\s*$",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        if (!match.Success || !decimal.TryParse(match.Groups["size"].Value,
                NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var size))
        {
            return false;
        }

        var multiplier = match.Groups["unit"].Value.ToUpperInvariant() switch
        {
            "" or "B" => 1m,
            "K" or "KB" or "KIB" => 1024m,
            "M" or "MB" or "MIB" => 1024m * 1024m,
            "G" or "GB" or "GIB" => 1024m * 1024m * 1024m,
            _ => 0m
        };
        var bytes = decimal.Ceiling(size * multiplier);
        if (bytes < 1 || bytes > 2048m * 1024m * 1024m)
        {
            return false;
        }

        partSize = (long)bytes;
        return true;
    }

    private async Task CombineFilesAsync()
    {
        var selected = GetSelectedOrCurrentNodes().Select(node => node.FullPath).FirstOrDefault(File.Exists);
        if (selected is null)
        {
            return;
        }

        var match = Regex.Match(selected, @"^(.*)\.(\d{3})$");
        if (!match.Success)
        {
            await OpenReportAsync("combine-files", "Select a numbered split-file part (for example name.001).");
            return;
        }

        var prefix = match.Groups[1].Value;
        var directory = Path.GetDirectoryName(prefix);
        var partDirectory = string.IsNullOrEmpty(directory) ? Directory.GetCurrentDirectory() : directory;
        var partPattern = new Regex(
            $"^{Regex.Escape(Path.GetFileName(prefix))}\\.(\\d{{3}})$",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        var partNumbers = Directory.EnumerateFiles(partDirectory)
            .Select(path => partPattern.Match(Path.GetFileName(path)))
            .Where(partMatch => partMatch.Success)
            .Select(partMatch => int.Parse(partMatch.Groups[1].Value, CultureInfo.InvariantCulture))
            .ToHashSet();
        if (!partNumbers.Contains(1))
        {
            await OpenReportAsync("combine-files", "The first split-file part (.001) is no longer available.");
            return;
        }

        var firstMissingPart = 1;
        while (partNumbers.Contains(firstMissingPart))
        {
            firstMissingPart++;
        }

        if (partNumbers.Any(number => number > firstMissingPart))
        {
            await OpenReportAsync("combine-files",
                $"Cannot combine split files: part {firstMissingPart:000} is missing, but later parts exist.");
            return;
        }

        var suggestedDestination = File.Exists(prefix) ? GetUniqueCopyPath(prefix, ".combined") : prefix;
        var destination = await _systemDialogService.GetFileAsync(suggestedDestination);
        if (string.IsNullOrWhiteSpace(destination))
        {
            return;
        }

        try
        {
            destination = Path.GetFullPath(destination);
            var destinationDirectory = Path.GetDirectoryName(destination);
            if (string.IsNullOrWhiteSpace(destinationDirectory) || !Directory.Exists(destinationDirectory))
            {
                await OpenReportAsync("combine-files", "The selected output directory does not exist.");
                return;
            }

            if (File.Exists(destination) || Directory.Exists(destination) ||
                string.Equals(destination, prefix + ".crc", StringComparison.OrdinalIgnoreCase) ||
                partNumbers.Any(number => string.Equals(destination, $"{prefix}.{number:000}",
                    OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal)))
            {
                await OpenReportAsync("combine-files", "The selected output path already exists or conflicts with a split part.");
                return;
            }
        }
        catch (Exception exception) when (exception is ArgumentException or IOException or UnauthorizedAccessException or NotSupportedException)
        {
            await OpenReportAsync("combine-files", $"The selected output path is invalid: {exception.Message}");
            return;
        }

        var temporaryPath = Path.Combine(
            Path.GetDirectoryName(destination) ?? Directory.GetCurrentDirectory(),
            $".riker-combine-{Guid.NewGuid():N}.tmp");
        var buffer = new byte[1024 * 1024];
        var parts = 0;
        var crcVerified = false;
        try
        {
            await using (var output = new FileStream(
                             temporaryPath, FileMode.CreateNew, FileAccess.Write, FileShare.None,
                             buffer.Length, FileOptions.Asynchronous))
            {
                for (var number = 1; number < firstMissingPart; number++)
                {
                    var partPath = $"{prefix}.{number:000}";
                    await using var part = File.OpenRead(partPath);
                    await part.CopyToAsync(output, buffer.Length);
                    parts++;
                }
            }

            var crcPath = prefix + ".crc";
            if (File.Exists(crcPath))
            {
                if (!SplitCrcInfo.TryParse(await File.ReadAllTextAsync(crcPath), out var expected))
                {
                    await OpenReportAsync("combine-files", $"Combine failed: CRC metadata is malformed: {crcPath}. No output was written.");
                    return;
                }
                if (!string.Equals(expected.FileName, Path.GetFileName(prefix), StringComparison.OrdinalIgnoreCase) ||
                    expected.PartCount > 0 && expected.PartCount != firstMissingPart - 1)
                {
                    await OpenReportAsync("combine-files",
                        $"Combine failed: CRC metadata does not match the selected parts ({expected.FileName}, {expected.PartCount} parts). No output was written.");
                    return;
                }

                var actualSize = new FileInfo(temporaryPath).Length;
                var actualCrc = await SplitCrcInfo.ComputeCrc32Async(temporaryPath);
                if (actualSize != expected.Size || actualCrc != expected.Crc32)
                {
                    await OpenReportAsync("combine-files",
                        $"Combine failed verification against {crcPath}: expected {expected.Size} bytes, CRC32 {expected.Crc32:X8}; got {actualSize} bytes, CRC32 {actualCrc:X8}. No output was written.");
                    return;
                }

                crcVerified = true;
            }

            File.Move(temporaryPath, destination);
        }
        finally
        {
            if (File.Exists(temporaryPath))
            {
                File.Delete(temporaryPath);
            }
        }

        Execute(ActivePanel?.RefreshCommand);
        await OpenReportAsync("combine-files",
            $"Combined {parts} parts into {destination}.{(crcVerified ? " CRC32 verified." : string.Empty)}");
    }

    private async Task EncodeFileAsync()
    {
        var sources = GetSelectedOrCurrentNodes().Select(node => node.FullPath).Where(File.Exists).ToArray();
        if (sources.Length == 0)
        {
            return;
        }

        var requestedFormat = await PromptAsync(
            "Encode file",
            "Encoding format (MIME, UUE, or XXE):",
            "MIME");
        if (string.IsNullOrWhiteSpace(requestedFormat))
        {
            return;
        }

        var format = requestedFormat.Trim().ToUpperInvariant();
        if (format is not ("MIME" or "BASE64" or "B64" or "UUE" or "UU" or "UUENCODE" or "XXE" or "XX" or "XXENCODE"))
        {
            await OpenReportAsync("encode-file", "Choose MIME, UUE, or XXE.");
            return;
        }

        var extension = format switch
        {
            "MIME" or "BASE64" or "B64" => ".b64",
            "UUE" or "UU" or "UUENCODE" => ".uue",
            _ => ".xxe"
        };
        var destinations = new List<string>(sources.Length);
        var destinationSet = new HashSet<string>(OperatingSystem.IsWindows()
            ? StringComparer.OrdinalIgnoreCase
            : StringComparer.Ordinal);
        foreach (var source in sources)
        {
            var suggestedPath = Path.Combine(
                Path.GetDirectoryName(source) ?? string.Empty,
                Path.GetFileName(source) + extension);
            var selectedPath = await _systemDialogService.GetFileAsync(suggestedPath);
            if (string.IsNullOrWhiteSpace(selectedPath))
            {
                return;
            }

            var destination = Path.GetFullPath(selectedPath);
            if (!destinationSet.Add(destination))
            {
                await OpenReportAsync("encode-file", $"Choose a different output file for each source: {destination}");
                return;
            }

            if (File.Exists(destination) || Directory.Exists(destination))
            {
                await OpenReportAsync("encode-file", $"The output path already exists: {destination}");
                return;
            }

            destinations.Add(destination);
        }

        var created = new List<string>();
        for (var index = 0; index < sources.Length; index++)
        {
            var source = sources[index];
            var name = Path.GetFileName(source);
            var destination = destinations[index];
            var destinationCreated = false;
            try
            {
                await Task.Run(() =>
                {
                    using var input = new FileStream(source, FileMode.Open, FileAccess.Read,
                        FileShare.Read, 64 * 1024, FileOptions.SequentialScan);
                    using var output = new FileStream(destination, FileMode.CreateNew, FileAccess.Write,
                        FileShare.None, 64 * 1024, FileOptions.SequentialScan);
                    destinationCreated = true;
                    using var writer = new StreamWriter(output, Encoding.ASCII);
                    switch (format)
                    {
                        case "MIME":
                        case "BASE64":
                        case "B64":
                            LegacyTransferEncoding.EncodeMime(input, writer, name);
                            break;
                        case "UUE":
                        case "UU":
                        case "UUENCODE":
                            LegacyTransferEncoding.EncodeUu(input, writer, name);
                            break;
                        default:
                            LegacyTransferEncoding.EncodeXx(input, writer, name);
                            break;
                    }
                });
                created.Add(destination);
            }
            catch
            {
                if (destinationCreated && File.Exists(destination))
                {
                    File.Delete(destination);
                }

                throw;
            }
        }

        Execute(ActivePanel?.RefreshCommand);
        await OpenReportAsync("encode-file", $"{format} encoded file(s) created:\n{string.Join('\n', created)}");
    }

    public static string DetectTransferFormat(string path, string text)
    {
        if (Regex.IsMatch(text ?? string.Empty, @"^begin-base64\s", RegexOptions.Multiline))
        {
            return "MIME";
        }

        if ((text ?? string.Empty).Contains("(This file must be converted with BinHex", StringComparison.Ordinal))
        {
            return "BINHEX";
        }

        if (Regex.IsMatch(text ?? string.Empty, @"^begin \d{3,4} ", RegexOptions.Multiline))
        {
            // Full 45-byte lines start with 'M' in UU and 'h' in XX encoding.
            return Regex.IsMatch(text, @"^begin \d{3,4} [^\n]*\n\s*h", RegexOptions.Multiline) ? "XXE" : "UUE";
        }

        return Path.GetExtension(path ?? string.Empty).ToLowerInvariant() switch
        {
            ".uue" or ".uu" => "UUE",
            ".xxe" => "XXE",
            ".hqx" => "BINHEX",
            _ => "MIME"
        };
    }

    private async Task DecodeFileAsync()
    {
        var sources = GetSelectedOrCurrentNodes().Select(node => node.FullPath).Where(File.Exists).ToArray();
        var source = sources.FirstOrDefault();
        if (source is null)
        {
            return;
        }

        string combinedInput = null;
        try
        {
            combinedInput = await CreateCombinedTransferInputAsync(sources);
            var preview = await ReadTransferPreviewAsync(combinedInput);
            var defaultFormat = DetectTransferFormat(source, preview);
            var requestedFormat = await PromptAsync(
                "Decode file",
                "Encoding format (MIME, UUE, XXE, or BinHex):",
                defaultFormat);
            if (string.IsNullOrWhiteSpace(requestedFormat))
            {
                return;
            }

            var format = requestedFormat.Trim().ToUpperInvariant();
            BinHexDecodedFile binHex = null;
            string embeddedName;
            switch (format)
            {
                case "MIME":
                case "BASE64":
                case "B64":
                    embeddedName = LegacyTransferEncoding.GetMimeFileName(preview);
                    break;
                case "UUE":
                case "UU":
                case "UUENCODE":
                case "XXE":
                case "XX":
                case "XXENCODE":
                    embeddedName = LegacyTransferEncoding.GetEmbeddedFileName(preview);
                    break;
                case "BINHEX":
                case "BINHEX4":
                case "HQX":
                    binHex = LegacyTransferEncoding.DecodeBinHex(
                        await File.ReadAllTextAsync(combinedInput, Encoding.ASCII));
                    embeddedName = binHex.FileName;
                    break;
                default:
                    await OpenReportAsync("decode-file", "Choose MIME, UUE, XXE, or BinHex.");
                    return;
            }

            var sourceDirectory = Path.GetDirectoryName(source) ?? string.Empty;
            var outputName = !string.IsNullOrWhiteSpace(embeddedName)
                ? Path.GetFileName(embeddedName)
                : source.EndsWith(".b64", StringComparison.OrdinalIgnoreCase)
                    ? Path.GetFileName(source[..^4])
                    : Path.GetFileName(source) + ".decoded";
            var suggestedDestination = Path.Combine(sourceDirectory, outputName);
            var selectedDestination = await _systemDialogService.GetFileAsync(suggestedDestination);
            if (string.IsNullOrWhiteSpace(selectedDestination))
            {
                return;
            }

            var destination = Path.GetFullPath(selectedDestination);
            var temporaryDestination = destination + $".riker-decode-{Guid.NewGuid():N}.tmp";
            try
            {
                await using (var output = new FileStream(
                                 temporaryDestination, FileMode.CreateNew, FileAccess.Write, FileShare.None,
                                 81920, FileOptions.Asynchronous))
                {
                    if (binHex is not null)
                    {
                        await output.WriteAsync(binHex.DataFork);
                    }
                    else
                    {
                        using var input = new StreamReader(combinedInput, Encoding.ASCII, false, 81920);
                        switch (format)
                        {
                            case "MIME":
                            case "BASE64":
                            case "B64":
                                LegacyTransferEncoding.DecodeMime(input, output);
                                break;
                            case "UUE":
                            case "UU":
                            case "UUENCODE":
                                LegacyTransferEncoding.DecodeUu(input, output);
                                break;
                            default:
                                LegacyTransferEncoding.DecodeXx(input, output);
                                break;
                        }
                    }
                    await output.FlushAsync();
                }

                File.Move(temporaryDestination, destination);
            }
            catch
            {
                if (File.Exists(temporaryDestination))
                {
                    File.Delete(temporaryDestination);
                }

                throw;
            }

            Execute(ActivePanel?.RefreshCommand);
            await OpenReportAsync("decode-file", $"Decoded file created: {destination}");
        }
        catch (Exception exception)
        {
            await OpenReportAsync("decode-file", $"Unable to decode {source}: {exception.Message}");
        }
        finally
        {
            if (combinedInput is not null && File.Exists(combinedInput))
            {
                File.Delete(combinedInput);
            }
        }
    }

    private static async Task<string> CreateCombinedTransferInputAsync(IEnumerable<string> sources)
    {
        var path = Path.Combine(Path.GetTempPath(), $"riker-transfer-{Guid.NewGuid():N}.tmp");
        try
        {
            await using var output = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None,
                81920, FileOptions.Asynchronous | FileOptions.SequentialScan);
            foreach (var source in sources)
            {
                await using var input = new FileStream(source, FileMode.Open, FileAccess.Read, FileShare.Read,
                    81920, FileOptions.Asynchronous | FileOptions.SequentialScan);
                await input.CopyToAsync(output);
                output.WriteByte((byte)'\n');
            }
            await output.FlushAsync();
            return path;
        }
        catch
        {
            if (File.Exists(path))
            {
                File.Delete(path);
            }
            throw;
        }
    }

    private static async Task<string> ReadTransferPreviewAsync(string path)
    {
        const int maximumCharacters = 256 * 1024;
        using var reader = new StreamReader(path, Encoding.ASCII, false, 81920);
        var buffer = new char[maximumCharacters];
        var count = await reader.ReadBlockAsync(buffer, 0, buffer.Length);
        return new string(buffer, 0, count);
    }

    private async Task PrintDirectoryAsync(bool recursive)
    {
        var directory = ActivePanel?.CurrentDirectory;
        if (string.IsNullOrWhiteSpace(directory) || !Directory.Exists(directory))
        {
            return;
        }

        var parameter = new PrintNavigationParameter(
            PrintSourceKind.DirectoryListing, directory, recursive);
        await _dialogService.ShowDialogAsync(nameof(PrintDialogViewModel), parameter);
    }

    private async Task PrintCurrentFileAsync()
    {
        var files = GetSelectedOrCurrentNodes().Select(node => node.FullPath)
            .Where(File.Exists).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
        if (files.Length > 0)
        {
            var parameter = new PrintNavigationParameter(PrintSourceKind.File, files);
            await _dialogService.ShowDialogAsync(nameof(PrintDialogViewModel), parameter);
        }
    }

    private Task CopyWithinPanelAsync() => FileTransferWorkflow.RunAsync(
        GetSelectedOrCurrentNodes().Select(node => node.FullPath).ToArray(), false,
        _filesOperationsMediator, _dialogService, _operationsService, samePanel: true);

    private static string GetUniqueCopyPath(string path, string suffix = " - Copy")
    {
        if (!File.Exists(path) && !Directory.Exists(path))
        {
            return path;
        }

        var directory = Path.GetDirectoryName(path) ?? string.Empty;
        var extension = File.Exists(path) ? Path.GetExtension(path) : string.Empty;
        var name = File.Exists(path) ? Path.GetFileNameWithoutExtension(path) : Path.GetFileName(path);
        for (var index = 1; ; index++)
        {
            var number = index == 1 ? string.Empty : $" ({index})";
            var candidate = Path.Combine(directory, $"{name}{suffix}{number}{extension}");
            if (!File.Exists(candidate) && !Directory.Exists(candidate))
            {
                return candidate;
            }
        }
    }

    private async Task SetCustomFilterAsync()
    {
        var panel = ActivePanel;
        if (panel is null) return;
        var mask = await PromptAsync("Custom filter", "Include masks separated by spaces (or ;), then optional | excludes (example: *.txt *.log|temp*):", "*.*");
        if (string.IsNullOrWhiteSpace(mask)) return;
        _ = new FileNameFilter(mask);
        panel.SearchViewModel.IsRegexSearchEnabled = false;
        panel.SearchViewModel.IsRecursiveSearchEnabled = false;
        panel.SearchViewModel.SearchText = mask;
        panel.SearchViewModel.IsSearchEnabled = true;
    }

    private async Task SelectGroupAsync(bool select, bool? includeDirectories = null)
    {
        var panel = ActivePanel;
        if (panel is null)
        {
            return;
        }

        var parameter = new TextInputNavigationParameter(select ? "Select group" : "Unselect group",
            "Enter masks separated by spaces (or ;), then optional | excludes (example: *.txt *.log|temp*):", "*.*",
            showSelectionOptions: true, includeDirectories: includeDirectories ?? !select);
        var options = await _dialogService.ShowDialogAsync<TextInputDialogResult, TextInputNavigationParameter>(
            nameof(TextInputDialogViewModel), parameter);
        if (string.IsNullOrWhiteSpace(options?.Text))
        {
            return;
        }

        var filter = new FileNameFilter(options.Text, options.CaseSensitive);
        var matches = panel.FileSystemNodes
            .Where(node => node is not IDirectoryViewModel {IsParentDirectory: true})
            .Where(node => options.IncludeDirectories || node is not IDirectoryViewModel)
            .Where(node => filter.IsMatch(node.FullName))
            .ToArray();
        var selected = panel.SelectedFileSystemNodes.Select(node => node.FullPath);
        var paths = matches.Select(node => node.FullPath);
        panel.SetSelectedPaths(select
            ? selected.Union(paths, StringComparer.Ordinal)
            : selected.Except(paths, StringComparer.Ordinal));
    }

    private async Task ComparePanelFilesAsync()
    {
        var sourcePanel = ActivePanel;
        var targetPanel = InactivePanel;
        if (sourcePanel is null || targetPanel is null)
        {
            throw new InvalidOperationException("Two file panes are required to compare directories.");
        }
        if (sourcePanel.HasVirtualPanel || targetPanel.HasVirtualPanel ||
            _filesOperationsMediator.RemotePanelViewModel is not null)
        {
            throw new InvalidOperationException("Return both panes to local file listings before comparing directories.");
        }

        var options = await _dialogService.ShowDialogAsync<CompareDirectoriesDialogResult>(
            nameof(CompareDirectoriesDialogViewModel));
        if (options is null)
        {
            return;
        }

        if (options.CompareSubdirectories)
        {
            await CompareRecursiveDirectoriesAsync(sourcePanel, targetPanel, options);
            return;
        }

        var sourceFiles = sourcePanel.FileSystemNodes.OfType<IFileViewModel>().ToArray();
        var targetFiles = targetPanel.FileSystemNodes.OfType<IFileViewModel>().ToArray();
        var sourceDifferences = await FindDifferentFilesAsync(sourceFiles, targetFiles, options);
        var targetDifferences = await FindDifferentFilesAsync(targetFiles, sourceFiles, options);
        sourcePanel.SetSelectedPaths(sourceDifferences);
        targetPanel.SetSelectedPaths(targetDifferences);
    }

    private static async Task CompareRecursiveDirectoriesAsync(
        IFilesPanelViewModel sourcePanel, IFilesPanelViewModel targetPanel,
        CompareDirectoriesDialogResult options)
    {
        var sourcePaths = FileSystemAnalysis.EnumerateFiles(new[] {sourcePanel.CurrentDirectory});
        var targetPaths = FileSystemAnalysis.EnumerateFiles(new[] {targetPanel.CurrentDirectory});
        var sourceDifferences = await FindDifferentPathsAsync(
            sourcePanel.CurrentDirectory, sourcePaths.Files, targetPanel.CurrentDirectory, targetPaths.Files, options);
        var targetDifferences = await FindDifferentPathsAsync(
            targetPanel.CurrentDirectory, targetPaths.Files, sourcePanel.CurrentDirectory, sourcePaths.Files, options);
        await Task.WhenAll(
            sourcePanel.ShowOnlyPathsAndSelectAsync(sourceDifferences, sourceDifferences),
            targetPanel.ShowOnlyPathsAndSelectAsync(targetDifferences, targetDifferences));
    }

    private static async Task<string[]> FindDifferentPathsAsync(
        string sourceRoot, IReadOnlyList<string> sourcePaths, string targetRoot,
        IReadOnlyList<string> targetPaths, CompareDirectoriesDialogResult options)
    {
        var comparer = options.CaseSensitiveNames ? StringComparer.Ordinal : StringComparer.OrdinalIgnoreCase;
        var targetByRelativePath = targetPaths.ToLookup(
            path => Path.GetRelativePath(targetRoot, path), comparer);
        var differences = new List<string>();
        foreach (var sourcePath in sourcePaths)
        {
            var relativePath = Path.GetRelativePath(sourceRoot, sourcePath);
            var counterparts = targetByRelativePath[relativePath];
            var hasMatch = false;
            foreach (var targetPath in counterparts)
            {
                var sourceInfo = new FileInfo(sourcePath);
                var targetInfo = new FileInfo(targetPath);
                if (options.CompareFileSizes && sourceInfo.Length != targetInfo.Length ||
                    options.CompareFileTimes && !TimestampsMatch(sourceInfo.LastWriteTime, targetInfo.LastWriteTime,
                        TimeSpan.FromSeconds(options.TimestampToleranceSeconds)))
                {
                    continue;
                }

                if (options.CompareFileContents && !await HaveSameFileContentsAsync(sourcePath, targetPath))
                {
                    continue;
                }

                hasMatch = true;
                break;
            }

            if (!hasMatch)
            {
                differences.Add(sourcePath);
            }
        }

        return differences.ToArray();
    }

    private static async Task<string[]> FindDifferentFilesAsync(
        IFileViewModel[] source, IFileViewModel[] target, CompareDirectoriesDialogResult options)
    {
        var comparer = options.CaseSensitiveNames ? StringComparer.Ordinal : StringComparer.OrdinalIgnoreCase;
        var targetByName = target.ToLookup(file => file.FullName, comparer);
        var differences = new List<string>();
        foreach (var file in source)
        {
            var hasMatch = false;
            foreach (var opposite in targetByName[file.FullName])
            {
                if (options.CompareFileSizes && file.Size != opposite.Size ||
                    options.CompareFileTimes && !TimestampsMatch(file.LastModifiedDateTime, opposite.LastModifiedDateTime,
                        TimeSpan.FromSeconds(options.TimestampToleranceSeconds)))
                {
                    continue;
                }

                if (options.CompareFileContents &&
                    !await HaveSameFileContentsAsync(file.FullPath, opposite.FullPath))
                {
                    continue;
                }

                hasMatch = true;
                break;
            }

            if (!hasMatch && !IsOlderThanEveryCounterpart(file, targetByName[file.FullName], options))
            {
                differences.Add(file.FullPath);
            }
        }

        return differences.ToArray();
    }

    // Total Commander marks only the newer file of a pair that differs; the older counterpart stays unmarked.
    private static bool IsOlderThanEveryCounterpart(
        IFileViewModel file, IEnumerable<IFileViewModel> counterparts, CompareDirectoriesDialogResult options)
    {
        if (!options.CompareFileTimes)
        {
            return false;
        }

        var tolerance = TimeSpan.FromSeconds(options.TimestampToleranceSeconds);
        var any = false;
        foreach (var opposite in counterparts)
        {
            any = true;
            if (opposite.LastModifiedDateTime - file.LastModifiedDateTime <= tolerance)
            {
                return false;
            }
        }

        return any;
    }

    private static async Task<bool> HaveSameFileContentsAsync(string firstPath, string secondPath)
    {
        await using var first = new FileStream(firstPath, FileMode.Open, FileAccess.Read, FileShare.Read,
            81920, FileOptions.Asynchronous | FileOptions.SequentialScan);
        await using var second = new FileStream(secondPath, FileMode.Open, FileAccess.Read, FileShare.Read,
            81920, FileOptions.Asynchronous | FileOptions.SequentialScan);
        if (first.Length != second.Length)
        {
            return false;
        }

        var firstBuffer = new byte[81920];
        var secondBuffer = new byte[81920];
        var remaining = first.Length;
        while (remaining > 0)
        {
            var bytesToRead = (int)Math.Min(firstBuffer.Length, remaining);
            await first.ReadExactlyAsync(firstBuffer.AsMemory(0, bytesToRead));
            await second.ReadExactlyAsync(secondBuffer.AsMemory(0, bytesToRead));
            for (var index = 0; index < bytesToRead; index++)
            {
                if (firstBuffer[index] != secondBuffer[index])
                {
                    return false;
                }
            }

            remaining -= bytesToRead;
        }

        return first.ReadByte() == -1 && second.ReadByte() == -1;
    }

    // FAT stores two-second timestamps, so equal-looking files may differ by up to two seconds.
    private static readonly TimeSpan TimestampTolerance = TimeSpan.FromSeconds(2);

    public static bool TimestampsMatch(DateTime first, DateTime second, TimeSpan? tolerance = null) =>
        (first - second).Duration() <= (tolerance ?? TimestampTolerance);

    private async Task MarkNewerFilesAsync()
    {
        var source = ActivePanel;
        var target = InactivePanel;
        if (source is null || target is null || source.HasVirtualPanel || target.HasVirtualPanel ||
            _filesOperationsMediator.RemotePanelViewModel is not null)
        {
            throw new InvalidOperationException("Two local file listings are required to mark newer files.");
        }

        var sourceFiles = source.FileSystemNodes.OfType<IFileViewModel>().ToArray();
        var targetFiles = target.FileSystemNodes.OfType<IFileViewModel>().ToArray();
        var sourceChanges = FindMarkNewerFiles(sourceFiles, targetFiles);
        var targetChanges = FindMarkNewerFiles(targetFiles, sourceFiles);
        await Task.WhenAll(
            source.ShowOnlyPathsAndSelectAsync(sourceChanges.VisiblePaths, sourceChanges.SelectedPaths),
            target.ShowOnlyPathsAndSelectAsync(targetChanges.VisiblePaths, targetChanges.SelectedPaths));
    }

    private static (string[] VisiblePaths, string[] SelectedPaths) FindMarkNewerFiles(
        IFileViewModel[] files, IFileViewModel[] oppositeFiles)
    {
        var oppositeByName = oppositeFiles.ToLookup(file => file.FullName, StringComparer.OrdinalIgnoreCase);
        var visiblePaths = new List<string>();
        var selectedPaths = new List<string>();

        foreach (var file in files)
        {
            var counterparts = oppositeByName[file.FullName].ToArray();
            if (counterparts.Length == 0)
            {
                visiblePaths.Add(file.FullPath);
                selectedPaths.Add(file.FullPath);
                continue;
            }

            if (counterparts.Any(opposite => opposite.Size == file.Size &&
                                             TimestampsMatch(opposite.LastModifiedDateTime, file.LastModifiedDateTime)))
            {
                continue;
            }

            visiblePaths.Add(file.FullPath);
            if (file.LastModifiedDateTime > counterparts.Max(opposite => opposite.LastModifiedDateTime).Add(TimestampTolerance))
            {
                selectedPaths.Add(file.FullPath);
            }
        }

        return (visiblePaths.ToArray(), selectedPaths.ToArray());
    }

    private async Task CalculateOccupiedSpaceAsync(bool currentDirectoryContents)
    {
        var paths = currentDirectoryContents
            ? ActivePanel?.FileSystemNodes
                .Where(node => node is not IDirectoryViewModel {IsParentDirectory: true})
                .Select(node => node.FullPath)
                .Where(path => File.Exists(path) || Directory.Exists(path))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToArray()
            : GetSelectedOrCurrentNodes()
                .Select(node => node.FullPath)
                .Where(path => File.Exists(path) || Directory.Exists(path))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToArray();

        if (paths is null || paths.Length == 0)
        {
            var currentDirectory = ActivePanel?.CurrentDirectory;
            paths = !string.IsNullOrWhiteSpace(currentDirectory) && Directory.Exists(currentDirectory)
                ? new[] {currentDirectory}
                : Array.Empty<string>();
        }
        if (paths.Length == 0)
        {
            return;
        }

        var results = await Task.Run(() => paths.Select(path => FileSystemAnalysis.CalculateSize(path)).ToArray());
        if (ActivePanel is not null)
        {
            var calculatedSizes = results.ToDictionary(result => Path.GetFullPath(result.Path),
                result => result.SkippedEntries == 0 && !result.IsTruncated ? result.Bytes : (long?)null,
                StringComparer.OrdinalIgnoreCase);
            foreach (var directory in ActivePanel.FileSystemNodes.OfType<IDirectoryViewModel>())
            {
                if (calculatedSizes.TryGetValue(Path.GetFullPath(directory.FullPath), out var calculatedSize))
                {
                    directory.SetCalculatedSize(calculatedSize);
                }
            }
        }
        if (currentDirectoryContents)
        {
            ActivePanel?.SetViewMode(PanelViewMode.Full);
            if (results.All(result => result.SkippedEntries == 0 && !result.IsTruncated))
            {
                return;
            }
        }

        var report = new StringBuilder()
            .AppendLine(currentDirectoryContents
                ? "RikerCommander occupied space for current panel entries (some results are incomplete)"
                : "RikerCommander occupied space for selected entries")
            .AppendLine();

        long totalBytes = 0;
        var totalFiles = 0;
        var totalDirectories = 0;
        var totalSkipped = 0;
        foreach (var result in results)
        {
            totalBytes = totalBytes > long.MaxValue - result.Bytes ? long.MaxValue : totalBytes + result.Bytes;
            totalFiles += result.FileCount;
            totalDirectories += result.DirectoryCount;
            totalSkipped += result.SkippedEntries;
            report.Append(result.Path)
                .Append("\t")
                .Append(FormatBytes(result.Bytes))
                .Append(" (").Append(result.Bytes).Append(" bytes)")
                .Append("\tfiles: ").Append(result.FileCount)
                .Append("\tdirectories: ").Append(result.DirectoryCount)
                .Append("\tskipped: ").Append(result.SkippedEntries);
            if (result.IsTruncated)
            {
                report.Append("\tTRUNCATED at ").Append(FileSystemAnalysis.DefaultMaximumEntries).Append(" entries");
            }
            report.AppendLine();
        }

        report.AppendLine()
            .Append("TOTAL\t").Append(FormatBytes(totalBytes)).Append(" (").Append(totalBytes).Append(" bytes)")
            .Append("\tfiles: ").Append(totalFiles)
            .Append("\tdirectories: ").Append(totalDirectories)
            .Append("\tskipped: ").Append(totalSkipped)
            .AppendLine()
            .AppendLine("Symbolic links/reparse points are not traversed; inaccessible entries are counted as skipped.");

        await OpenReportAsync(currentDirectoryContents ? "occupied-space-panel" : "occupied-space-selection", report.ToString());
    }

    private static string FormatBytes(long bytes)
    {
        string[] units = {"B", "KiB", "MiB", "GiB", "TiB", "PiB", "EiB"};
        var value = (double)Math.Max(0, bytes);
        var unit = 0;
        while (value >= 1024 && unit < units.Length - 1)
        {
            value /= 1024;
            unit++;
        }

        return unit == 0 ? $"{bytes} {units[unit]}" : $"{value:0.##} {units[unit]}";
    }

    private async Task ShowDirectoryTreeAsync()
    {
        var root = ActivePanel?.CurrentDirectory;
        if (string.IsNullOrWhiteSpace(root) || !Directory.Exists(root))
        {
            return;
        }

        DirectoryTreeScanResult tree;
        try
        {
            tree = await Task.Run(() => FileSystemAnalysis.BuildDirectoryTree(root));
        }
        catch (Exception exception)
        {
            await OpenReportAsync("directory-tree", $"Unable to scan {root}: {exception.Message}");
            return;
        }

        var report = new StringBuilder()
            .AppendLine("RikerCommander directory tree")
            .AppendLine("Enter the number shown in the first column to navigate to a directory.")
            .AppendLine();
        foreach (var entry in tree.Entries)
        {
            report.Append(entry.Index.ToString().PadLeft(6))
                .Append("  ")
                .Append(' ', entry.Depth * 2)
                .AppendLine(entry.Name);
        }
        report.AppendLine()
            .Append("Directories: ").Append(tree.Entries.Count)
            .Append("; skipped: ").Append(tree.SkippedDirectories)
            .Append("; truncated: ").AppendLine(tree.IsTruncated ? "yes" : "no");
        await OpenReportAsync("directory-tree", report.ToString());

        var choice = await PromptAsync(
            "Directory tree",
            $"Directory number to open (0-{Math.Max(0, tree.Entries.Count - 1)}), or leave empty to keep the current directory:",
            "0");
        if (int.TryParse(choice, out var selectedIndex) && selectedIndex >= 0 && selectedIndex < tree.Entries.Count)
        {
            ActivePanel!.CurrentDirectory = tree.Entries[selectedIndex].Path;
        }
    }

    private Task ShowKeyboardShortcutsAsync() =>
        _dialogService.ShowDialogAsync(nameof(KeyboardShortcutsDialogViewModel));

    private Task ShowSystemInformationAsync()
    {
        var assembly = typeof(MenuViewModel).Assembly;
        using var process = Process.GetCurrentProcess();
        var memory = GC.GetGCMemoryInfo();
        var report = new StringBuilder()
            .AppendLine("RikerCommander system information")
            .AppendLine()
            .AppendLine("Application")
            .AppendLine($"Name: {assembly.GetName().Name}")
            .AppendLine($"Version: {assembly.GetName().Version}")
            .AppendLine($"Location: {assembly.Location}")
            .AppendLine($"Process ID: {Environment.ProcessId}")
            .AppendLine($"Process architecture: {RuntimeInformation.ProcessArchitecture}")
            .AppendLine($"Working set: {FormatBytes(process.WorkingSet64)}")
            .AppendLine($"Private memory: {FormatBytes(process.PrivateMemorySize64)}")
            .AppendLine()
            .AppendLine("Operating system and runtime")
            .AppendLine($"OS: {RuntimeInformation.OSDescription}")
            .AppendLine($"OS architecture: {RuntimeInformation.OSArchitecture}")
            .AppendLine($"Runtime: {RuntimeInformation.FrameworkDescription}")
            .AppendLine($"Runtime identifier: {RuntimeInformation.RuntimeIdentifier}")
            .AppendLine($"Machine: {Environment.MachineName}")
            .AppendLine($"User: {Environment.UserName}")
            .AppendLine($"Processors: {Environment.ProcessorCount}")
            .AppendLine($"64-bit OS: {Environment.Is64BitOperatingSystem}")
            .AppendLine($"System page size: {FormatBytes(Environment.SystemPageSize)}")
            .AppendLine($"GC heap: {FormatBytes(memory.HeapSizeBytes)}")
            .AppendLine($"Available memory limit: {FormatBytes(memory.TotalAvailableMemoryBytes)}")
            .AppendLine()
            .AppendLine("File panels")
            .AppendLine($"Active: {ActivePanel?.CurrentDirectory ?? "(not available)"}")
            .AppendLine($"Inactive: {InactivePanel?.CurrentDirectory ?? "(not available)"}")
            .AppendLine()
            .AppendLine("Volumes");

        foreach (var drive in DriveInfo.GetDrives())
        {
            try
            {
                report.Append($"{drive.Name} ({drive.DriveType})");
                if (!drive.IsReady)
                {
                    report.AppendLine(" - not ready");
                    continue;
                }

                report.Append(" - ").Append(string.IsNullOrWhiteSpace(drive.VolumeLabel) ? "(no label)" : drive.VolumeLabel)
                    .Append(", ").Append(drive.DriveFormat)
                    .Append(", total ").Append(FormatBytes(drive.TotalSize))
                    .Append(", free ").Append(FormatBytes(drive.AvailableFreeSpace))
                    .AppendLine();
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or InvalidOperationException)
            {
                report.Append(" - unavailable: ").AppendLine(exception.Message);
            }
        }

        return OpenReportAsync("system-information", report.ToString());
    }

    private async Task ShowVolumeInformationAsync()
    {
        var directory = ActivePanel?.CurrentDirectory;
        if (string.IsNullOrWhiteSpace(directory))
        {
            return;
        }

        try
        {
            var root = Path.GetPathRoot(directory);
            if (string.IsNullOrWhiteSpace(root))
            {
                await OpenReportAsync("volume-information", $"Unable to determine the volume for {directory}.");
                return;
            }

            var drive = new DriveInfo(root);
            if (!drive.IsReady)
            {
                await OpenReportAsync("volume-information", $"Volume {drive.Name} is not ready.");
                return;
            }

            var requestedLabel = await PromptAllowEmptyAsync(
                "Volume label",
                $"Enter the label for {drive.Name}. Leave blank to clear it; cancel to leave unchanged:",
                drive.VolumeLabel);
            if (requestedLabel is null)
            {
                return;
            }

            var labelStatus = string.Empty;
            if (!string.Equals(requestedLabel, drive.VolumeLabel, StringComparison.Ordinal))
            {
                if (OperatingSystem.IsWindows())
                {
                    drive.VolumeLabel = requestedLabel;
                    drive = new DriveInfo(root);
                }
                else
                {
                    labelStatus = "Volume label changes are supported only on Windows.";
                }
            }

            var report = new StringBuilder()
                .AppendLine($"Name: {drive.Name}")
                .AppendLine($"Label: {drive.VolumeLabel}")
                .AppendLine($"Format: {drive.DriveFormat}")
                .AppendLine($"Type: {drive.DriveType}")
                .AppendLine($"Ready: {drive.IsReady}");
            if (!string.IsNullOrWhiteSpace(labelStatus))
            {
                report.AppendLine(labelStatus);
            }
            if (drive.IsReady)
            {
                report.AppendLine($"Total bytes: {drive.TotalSize}")
                    .AppendLine($"Available bytes: {drive.AvailableFreeSpace}");
            }

            await OpenReportAsync("volume-information", report.ToString());
        }
        catch (Exception exception)
        {
            await OpenReportAsync("volume-information", exception.Message);
        }
    }

    private async Task EditCommentsAsync()
    {
        var nodes = GetSelectedOrCurrentNodes();
        if (nodes.Length == 0)
        {
            return;
        }

        var entries = nodes.Select(node => new DirectoryCommentEntry(
            node.FullPath, node.FullName, node.Comment ?? string.Empty)).ToArray();
        var result = await _dialogService.ShowDialogAsync<DirectoryCommentsDialogResult, DirectoryCommentsNavigationParameter>(
            nameof(DirectoryCommentsDialogViewModel), new DirectoryCommentsNavigationParameter(entries));
        if (result is null)
        {
            return;
        }

        var changed = false;
        foreach (var entry in result.Entries)
        {
            var node = nodes.FirstOrDefault(candidate =>
                string.Equals(candidate.FullPath, entry.FullPath, StringComparison.Ordinal));
            if (node is null)
            {
                continue;
            }

            var comment = entry.Comment ?? string.Empty;
            if (string.Equals(comment, node.Comment ?? string.Empty, StringComparison.Ordinal))
            {
                continue;
            }

            try
            {
                await SaveDescriptionCommentAsync(node.FullPath, comment);
                node.Comment = comment;
                changed = true;
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or InvalidDataException)
            {
                await OpenReportAsync("edit-comment", $"Unable to save the comment for {node.FullName}.\n\n{exception.Message}");
                return;
            }
        }

        if (changed)
        {
            Execute(ActivePanel?.RefreshCommand);
        }
    }

    private static async Task SaveDescriptionCommentAsync(string filePath, string comment)
    {
        var directory = Path.GetDirectoryName(filePath);
        if (string.IsNullOrWhiteSpace(directory) || !Directory.Exists(directory))
        {
            throw new DirectoryNotFoundException($"The file's parent directory is unavailable: {directory}");
        }
        if (!File.Exists(filePath) && !Directory.Exists(filePath))
        {
            throw new FileNotFoundException("The selected file or directory is no longer available.", filePath);
        }

        var fileName = Path.GetFileName(filePath);
        if (fileName.Contains('"'))
        {
            throw new InvalidDataException("File names containing double quotes cannot be represented in descript.ion comments.");
        }

        var descriptionPath = Path.Combine(directory, "descript.ion");
        if (!File.Exists(descriptionPath) && string.IsNullOrWhiteSpace(comment))
        {
            return;
        }

        var lines = File.Exists(descriptionPath)
            ? (await File.ReadAllLinesAsync(descriptionPath)).ToList()
            : new List<string>();
        lines.RemoveAll(line => IsDescriptionForFile(line, fileName));
        if (!string.IsNullOrWhiteSpace(comment))
        {
            var name = fileName.Any(char.IsWhiteSpace) || fileName.StartsWith('#')
                ? $"\"{fileName}\""
                : fileName;
            lines.Add($"{name} {comment.Trim()}");
        }

        var temporaryPath = Path.Combine(directory, $".descript.ion-{Guid.NewGuid():N}.tmp");
        try
        {
            await File.WriteAllLinesAsync(temporaryPath, lines, new UTF8Encoding(false));
            File.Move(temporaryPath, descriptionPath, true);
        }
        finally
        {
            if (File.Exists(temporaryPath))
            {
                File.Delete(temporaryPath);
            }
        }
    }

    private static bool IsDescriptionForFile(string line, string fileName)
    {
        var content = line.TrimStart();
        if (content.Length == 0 || content.StartsWith('#'))
        {
            return false;
        }

        string entryName;
        if (content[0] == '"')
        {
            var closingQuote = content.IndexOf('"', 1);
            if (closingQuote < 0)
            {
                return false;
            }

            entryName = content[1..closingQuote];
        }
        else
        {
            var separator = content.IndexOfAny(new[] {' ', '\t'});
            if (separator < 0)
            {
                return false;
            }

            entryName = content[..separator];
        }

        return string.Equals(entryName, fileName, StringComparison.OrdinalIgnoreCase);
    }

    private Task OpenNetworkConnectionsAsync() =>
        _dialogService.ShowDialogAsync(nameof(NetworkConnectionsDialogViewModel));

    private void OpenDesktopFolder()
    {
        var desktop = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
        if (string.IsNullOrWhiteSpace(desktop))
        {
            desktop = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Desktop");
        }

        if (ActivePanel is not null && Directory.Exists(desktop))
        {
            ActivePanel.CurrentDirectory = desktop;
        }
    }

    private void OpenCurrentDirectoryInNewTab()
    {
        if (ActivePanel is not null && !string.IsNullOrWhiteSpace(ActivePanel.CurrentDirectory))
        {
            ActivePanel.TabsListViewModel.CreateNewTab(ActivePanel.CurrentDirectory);
        }
    }

    private async Task SendSelectedFilesByEmailAsync()
    {
        var selectedNodes = GetSelectedOrCurrentNodes().ToArray();
        if (selectedNodes.Length == 0)
        {
            await OpenReportAsync("email", "Select one or more files to attach to an email.");
            return;
        }

        var nonFiles = selectedNodes.Where(node => !File.Exists(node.FullPath)).ToArray();
        if (nonFiles.Length > 0)
        {
            await OpenReportAsync("email", "Email attachments must be existing files. Remove folders or unavailable items from the selection.");
            return;
        }

        if (_emailComposerService is null)
        {
            await OpenReportAsync("email", "The email composer is unavailable in this application configuration.");
            return;
        }

        try
        {
            var opened = await _emailComposerService.ComposeWithAttachmentsAsync(
                selectedNodes.Select(node => node.FullPath).ToArray());
            if (!opened)
            {
                await OpenReportAsync("email", "Email composition was cancelled in the mail client.");
            }
        }
        catch (Exception exception)
        {
            await OpenReportAsync("email", $"Unable to create an email with the selected attachments.\n\n{exception.Message}");
        }
    }

    private void ShowV5Preset()
    {
        if (ActivePanel is null)
        {
            return;
        }

        ActivePanel.SearchViewModel.IsRecursiveSearchEnabled = false;
        ActivePanel.SearchViewModel.IsRegexSearchEnabled = true;
        ActivePanel.SearchViewModel.IsSearchCaseSensitive = false;
        ActivePanel.SearchViewModel.SearchText = "^.*v5.*$";
        ActivePanel.SearchViewModel.IsSearchEnabled = true;
    }

    private Task ShowChecksumDialogAsync(bool verificationMode)
    {
        var files = GetSelectedOrCurrentNodes()
            .Select(node => node.FullPath)
            .ToArray();
        if (files.Length == 0 || ActivePanel is null)
        {
            return Task.CompletedTask;
        }

        var parameter = new ChecksumNavigationParameter(
            ActivePanel.CurrentDirectory,
            files,
            verificationMode);
        return _dialogService.ShowDialogAsync(nameof(ChecksumDialogViewModel), parameter);
    }

    private Task ShowDirectoryHotlistAsync()
    {
        if (ActivePanel is null || _favouriteDirectoriesService is null)
        {
            return Task.CompletedTask;
        }

        return _dialogService.ShowDialogAsync(nameof(DirectoryHotlistDialogViewModel),
            new DirectoryHotlistNavigationParameter(ActivePanel.CurrentDirectory));
    }

    private Task FindDuplicateFilesAsync()
    {
        if (ActivePanel is null)
        {
            return Task.CompletedTask;
        }

        var selectedDirectories = GetSelectedOrCurrentNodes()
            .Select(node => node.FullPath)
            .Where(Directory.Exists)
            .ToArray();
        var searchPaths = selectedDirectories.Length > 0
            ? selectedDirectories
            : new[] {ActivePanel.CurrentDirectory};

        return _dialogService.ShowDialogAsync(
            nameof(DuplicateFinderDialogViewModel),
            new DuplicateFinderNavigationParameter(searchPaths));
    }

    private async Task SynchronizeDirectoriesAsync()
    {
        var left = ActivePanel?.CurrentDirectory;
        var right = InactivePanel?.CurrentDirectory;
        if (string.IsNullOrWhiteSpace(left) || string.IsNullOrWhiteSpace(right) ||
            !Directory.Exists(left) || !Directory.Exists(right) ||
            string.Equals(Path.GetFullPath(left), Path.GetFullPath(right), StringComparison.OrdinalIgnoreCase))
        {
            await OpenReportAsync("directory-sync", "Open two different, accessible directories in the file panels first.");
            return;
        }

        try
        {
            var parameter = new DirectorySynchronizationNavigationParameter(left, right);
            await _dialogService.ShowDialogAsync(nameof(DirectorySynchronizationDialogViewModel), parameter);
            Execute(ActivePanel?.RefreshCommand);
            Execute(InactivePanel?.RefreshCommand);
        }
        catch (Exception exception)
        {
            await OpenReportAsync("directory-sync", $"Unable to synchronize these directories.\n\n{exception.Message}");
        }
    }

    private async Task OpenSelfExtractingArchiveAsync()
    {
        var source = GetSelectedOrCurrentNodes().Select(node => node.FullPath).FirstOrDefault(File.Exists);
        if (source is null)
        {
            return;
        }

        var destination = Path.Combine(Path.GetTempPath(), "RikerCommander", "Sfx",
            $"{Path.GetFileNameWithoutExtension(source)}-{DateTime.Now:yyyyMMdd-HHmmssfff}");
        try
        {
            Directory.CreateDirectory(destination);
            var root = Path.GetFullPath(destination);
            var prefix = Path.TrimEndingDirectorySeparator(root) + Path.DirectorySeparatorChar;
            var comparison = OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;
            const long maximumBytes = 2L * 1024 * 1024 * 1024;
            long totalBytes = 0;
            using var archive = ZipFile.OpenRead(source);
            if (archive.Entries.Count > 10000)
                throw new InvalidDataException("Archive contains too many entries.");
            foreach (var entry in archive.Entries)
            {
                if (((entry.ExternalAttributes >> 16) & 0xF000) == 0xA000 ||
                    Path.IsPathRooted(entry.FullName) || entry.FullName.Contains(':'))
                    throw new InvalidDataException($"Unsafe archive entry: {entry.FullName}");
                var target = Path.GetFullPath(Path.Combine(root,
                    entry.FullName.Replace('\\', Path.DirectorySeparatorChar)));
                if (!target.StartsWith(prefix, comparison))
                    throw new InvalidDataException($"Archive entry escapes destination: {entry.FullName}");
                if (entry.Length > maximumBytes - totalBytes)
                    throw new InvalidDataException("Archive exceeds extraction size limit.");
                totalBytes += entry.Length;
                var current = root;
                var parent = Path.GetDirectoryName(target)!;
                foreach (var part in Path.GetRelativePath(root, parent).Split(Path.DirectorySeparatorChar, StringSplitOptions.RemoveEmptyEntries))
                {
                    if (part == ".") continue;
                    current = Path.Combine(current, part);
                    if (File.Exists(current) || (Directory.Exists(current) &&
                        (File.GetAttributes(current) & FileAttributes.ReparsePoint) != 0))
                        throw new InvalidDataException($"Unsafe directory: {current}");
                    Directory.CreateDirectory(current);
                }
                if (string.IsNullOrEmpty(entry.Name))
                {
                    if (File.Exists(target) || (Directory.Exists(target) &&
                        (File.GetAttributes(target) & FileAttributes.ReparsePoint) != 0))
                        throw new InvalidDataException($"Unsafe directory: {target}");
                    Directory.CreateDirectory(target);
                }
                else
                {
                    if (File.Exists(target) || Directory.Exists(target))
                        throw new InvalidDataException($"Duplicate archive target: {entry.FullName}");
                    entry.ExtractToFile(target, false);
                }
            }

            ActivePanel!.CurrentDirectory = destination;
            await OpenReportAsync("sfx-open", $"Opened the ZIP-compatible self-extracting archive in a temporary read-only working directory:\n{destination}\n\nChanges there do not modify the original archive.");
        }
        catch (Exception exception)
        {
            try
            {
                if (Directory.Exists(destination)) Directory.Delete(destination, true);
            }
            catch
            {
                // Best-effort cleanup only.
            }
            await OpenReportAsync("sfx-open", $"Unable to open {source} as a ZIP-compatible self-extracting archive: {exception.Message}");
        }
    }

    private async Task NewFtpConnectionAsync()
    {
        var path = EnsureTextConfiguration("ftp-connections.txt",
            "# Riker Commander FTP profiles. One name|URI|user[|SFTP SHA256 host key] entry per line. Passwords are never stored here.\n");
        await _dialogService.ShowDialogAsync<FtpConnectionsDialogResult, FtpConnectionsNavigationParameter>(
            nameof(FtpConnectionsDialogViewModel), new FtpConnectionsNavigationParameter(path, false));
    }

    private async Task ConnectFtpAsync()
    {
        var path = EnsureTextConfiguration("ftp-connections.txt",
            "# Riker Commander FTP profiles. One name|URI|user[|SFTP SHA256 host key] entry per line. Passwords are never stored here.\n");
        var connection = await _dialogService
            .ShowDialogAsync<FtpConnectionsDialogResult, FtpConnectionsNavigationParameter>(
                nameof(FtpConnectionsDialogViewModel), new FtpConnectionsNavigationParameter(path, true));
        if (connection is null)
        {
            return;
        }
        var uri = connection.Uri;

        var credentials = await _dialogService.ShowDialogAsync<FtpCredentialsDialogResult, FtpCredentialsNavigationParameter>(
            nameof(FtpCredentialsDialogViewModel),
            new FtpCredentialsNavigationParameter(uri.GetLeftPart(UriPartial.Authority),
                string.IsNullOrWhiteSpace(connection.UserName)
                    ? uri.Scheme == "sftp" ? Environment.UserName : "anonymous"
                    : connection.UserName));
        if (credentials is null)
        {
            return;
        }

        var credential = new NetworkCredential(credentials.UserName, credentials.Password);
        FtpRemotePanelViewModel remotePanel = null;
        try
        {
            var panelOwner = ActivePanel;
            if (panelOwner is null)
            {
                throw new InvalidOperationException("No file panel is available for the remote session.");
            }

            remotePanel = new FtpRemotePanelViewModel(
                uri,
                credential,
                connection.HostKeyFingerprint,
                () => InactivePanel?.CurrentDirectory,
                GetInactivePanelTransferSource,
                PromptAsync,
                () => Execute(InactivePanel?.RefreshCommand),
                panelOwner.Activate,
                _showFtpHiddenFiles,
                showHidden =>
                {
                    _showFtpHiddenFiles = showHidden;
                    _ = SaveFtpStateAsync(_activeFtpCredential?.UserName);
                },
                currentUri =>
                {
                    _activeFtpUri = currentUri;
                    _ = SaveFtpStateAsync(_activeFtpCredential?.UserName);
                },
                () => _ = DisconnectFtpAsync());
            await remotePanel.InitializeAsync();
            _activeFtpUri = uri;
            _activeFtpCredential = credential;
            _activeFtpHostKeyFingerprint = connection.HostKeyFingerprint;
            await SaveFtpStateAsync(credentials.UserName);
            _filesOperationsMediator.ShowRemotePanel(remotePanel, panelOwner);
            remotePanel = null;
        }
        catch (Exception exception)
        {
            remotePanel?.Dispose();
            await OpenReportAsync("ftp-connect", $"Unable to connect to {uri}: {exception.Message}");
        }
    }

    private async Task DisconnectFtpAsync()
    {
        var disconnected = _activeFtpUri?.AbsoluteUri;
        _activeFtpUri = null;
        _activeFtpCredential = null;
        _activeFtpHostKeyFingerprint = null;
        _filesOperationsMediator?.CloseRemotePanel();
        await SaveFtpStateAsync();
        if (disconnected is null)
        {
            await OpenReportAsync("ftp-disconnect", "No FTP/FTPS/SFTP or PORT peer session is active in Riker Commander.");
        }
    }

    private async Task ToggleFtpHiddenFilesAsync()
    {
        _showFtpHiddenFiles = !_showFtpHiddenFiles;
        var remotePanel = _filesOperationsMediator?.RemotePanelViewModel;
        if (remotePanel is not null)
        {
            remotePanel.SetShowHiddenFiles(_showFtpHiddenFiles);
            return;
        }

        await SaveFtpStateAsync(_activeFtpCredential?.UserName);
    }

    private async Task DownloadFtpListAsync()
    {
        if (_systemDialogService is null || ActivePanel is null)
        {
            return;
        }

        var source = await _systemDialogService.OpenFileAsync(Path.Combine(ActivePanel.CurrentDirectory, "download-list.txt"));
        if (string.IsNullOrWhiteSpace(source))
        {
            return;
        }

        var report = new StringBuilder()
            .AppendLine($"Download list: {source}")
            .AppendLine($"Destination: {ActivePanel.CurrentDirectory}")
            .AppendLine();
        var success = 0;
        var failed = 0;
        var lineNumber = 0;
        foreach (var rawLine in await File.ReadAllLinesAsync(source))
        {
            lineNumber++;
            var value = rawLine.Trim().Trim('"');
            if (string.IsNullOrWhiteSpace(value) || value.StartsWith('#'))
            {
                continue;
            }

            Uri uri;
            if (!Uri.TryCreate(value, UriKind.Absolute, out uri) && _activeFtpUri is not null)
            {
                Uri.TryCreate(_activeFtpUri, value, out uri);
            }
            if (uri is null || !string.IsNullOrEmpty(uri.UserInfo) ||
                 (uri.Scheme != "ftp" && uri.Scheme != "ftps" && uri.Scheme != "sftp" &&
                 uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
            {
                report.AppendLine($"ERROR\tline {lineNumber}\tUnsupported or relative URI without an active FTP connection: {value}");
                failed++;
                continue;
            }

            var fileName = Uri.UnescapeDataString(Path.GetFileName(uri.AbsolutePath));
            if (string.IsNullOrWhiteSpace(fileName) || fileName is "." or "..")
            {
                fileName = $"download-{lineNumber:D4}";
            }
            var destination = GetUniqueDestinationPath(ActivePanel.CurrentDirectory, fileName);
            var temporary = destination + $".rikercommander-{Guid.NewGuid():N}.tmp";
            try
            {
                var credential = FtpDownloadSecurity.IsSameAuthority(uri, _activeFtpUri)
                    ? _activeFtpCredential
                    : null;
                var hostKeyFingerprint = FtpDownloadSecurity.IsSameAuthority(uri, _activeFtpUri)
                    ? _activeFtpHostKeyFingerprint
                    : null;
                await DownloadRemoteFileAsync(uri, temporary, credential, hostKeyFingerprint);
                File.Move(temporary, destination);
                report.AppendLine($"OK\t{uri}\t{destination}");
                success++;
            }
            catch (Exception exception)
            {
                if (File.Exists(temporary))
                {
                    File.Delete(temporary);
                }
                report.AppendLine($"ERROR\t{uri}\t{exception.Message}");
                failed++;
            }
        }

        report.AppendLine().AppendLine($"Downloaded: {success}; failed: {failed}");
        Execute(ActivePanel.RefreshCommand);
        await OpenReportAsync("ftp-download-list", report.ToString());
    }

    private static async Task DownloadRemoteFileAsync(Uri uri, string destination, NetworkCredential credential,
        string hostKeyFingerprint)
    {
        if (uri.Scheme is "http" or "https")
        {
            using var client = new HttpClient {Timeout = TimeSpan.FromMinutes(2)};
            using var response = await client.GetAsync(uri, HttpCompletionOption.ResponseHeadersRead);
            response.EnsureSuccessStatusCode();
            await using var input = await response.Content.ReadAsStreamAsync();
            await using var output = new FileStream(destination, FileMode.CreateNew, FileAccess.Write, FileShare.None, 81920, true);
            await input.CopyToAsync(output);
            return;
        }

        await FtpRemoteClient.DownloadFileAsync(uri, destination, credential, hostKeyFingerprint);
    }

    private static string GetUniqueDestinationPath(string directory, string fileName)
    {
        var safeName = Path.GetFileName(fileName);
        var candidate = Path.Combine(directory, safeName);
        if (!File.Exists(candidate) && !Directory.Exists(candidate))
        {
            return candidate;
        }

        var stem = Path.GetFileNameWithoutExtension(safeName);
        var extension = Path.GetExtension(safeName);
        for (var index = 1; index < 10_000; index++)
        {
            candidate = Path.Combine(directory, $"{stem} ({index}){extension}");
            if (!File.Exists(candidate) && !Directory.Exists(candidate))
            {
                return candidate;
            }
        }
        throw new IOException($"Unable to allocate a destination name for '{safeName}'.");
    }

    private async Task<string> SaveFtpStateAsync(string userName = null)
    {
        var statePath = EnsureTextConfiguration("ftp-state.txt",
            "# Riker Commander FTP state. Passwords are never persisted.\n");
        await File.WriteAllLinesAsync(statePath, new[]
        {
            $"active={_activeFtpUri?.AbsoluteUri ?? string.Empty}",
            $"user={userName ?? string.Empty}",
            $"show-hidden={_showFtpHiddenFiles.ToString().ToLowerInvariant()}"
        });
        return statePath;
    }

    private async Task OpenPortConnectionAsync()
    {
        var connection = await _dialogService
            .ShowDialogAsync<PortConnectionDialogResult, PortConnectionNavigationParameter>(
                nameof(PortConnectionDialogViewModel),
                new PortConnectionNavigationParameter(ActivePanel?.CurrentDirectory));
        if (connection is null)
        {
            return;
        }

        var credential = new NetworkCredential("port-session", connection.AccessCode);
        FtpRemotePanelViewModel remotePanel = null;
        try
        {
            var panelOwner = ActivePanel;
            if (panelOwner is null)
            {
                throw new InvalidOperationException("No file panel is available for the PORT session.");
            }

            remotePanel = new FtpRemotePanelViewModel(
                connection.Uri,
                credential,
                string.Empty,
                () => InactivePanel?.CurrentDirectory,
                GetInactivePanelTransferSource,
                PromptAsync,
                () => Execute(InactivePanel?.RefreshCommand),
                panelOwner.Activate,
                _showFtpHiddenFiles,
                showHidden =>
                {
                    _showFtpHiddenFiles = showHidden;
                    _ = SaveFtpStateAsync();
                },
                currentUri =>
                {
                    _activeFtpUri = currentUri;
                    _ = SaveFtpStateAsync();
                },
                () => _ = DisconnectFtpAsync());
            await remotePanel.InitializeAsync();
            _activeFtpUri = connection.Uri;
            _activeFtpCredential = credential;
            _activeFtpHostKeyFingerprint = string.Empty;
            await SaveFtpStateAsync();
            _filesOperationsMediator.ShowRemotePanel(remotePanel, panelOwner);
            remotePanel = null;
        }
        catch (Exception exception)
        {
            remotePanel?.Dispose();
            credential.Password = string.Empty;
            await OpenReportAsync("port-connection",
                $"Unable to connect to {connection.Uri.Host}:{connection.Uri.Port}: {exception.Message}");
        }
    }

    private Task ShareDirectoryAsync() => ShowLocalSharesAsync();

    private Task UnshareDirectoryAsync() => ShowLocalSharesAsync();

    private Task ShowLocalSharesAsync()
    {
        var currentDirectory = ActivePanel?.CurrentDirectory ?? string.Empty;
        return _dialogService.ShowDialogAsync<LocalSharesNavigationParameter>(
            nameof(LocalSharesDialogViewModel), new LocalSharesNavigationParameter(currentDirectory));
    }

    private async Task RunUserCommandAsync()
    {
        var path = EnsureTextConfiguration("user-commands.txt",
            "# RikerCommander user commands. One name|command entry per line.\n# Example:\n# terminal-here|echo Current directory is available as %CAM_DIR%/$CAM_DIR\n");
        var name = await PromptAsync("User command", "Enter a command name from user-commands.txt:", string.Empty);
        if (string.IsNullOrWhiteSpace(name)) return;
        var entry = (await File.ReadAllLinesAsync(path))
            .Select(line => line.Split('|', 2, StringSplitOptions.TrimEntries))
            .FirstOrDefault(parts => parts.Length == 2 && string.Equals(parts[0], name.Trim(), StringComparison.OrdinalIgnoreCase));
        if (entry is null)
        {
            await OpenReportAsync("user-command", $"Command '{name}' was not found. Edit the Start menu file first:\n{path}");
            return;
        }

        var selectedPath = GetSelectedOrCurrentNodes().Select(node => node.FullPath).FirstOrDefault();
        var allSelected = GetSelectedOrCurrentNodes().Select(node => node.FullPath).ToArray();
        var expanded = ExpandUserCommandPlaceholders(entry[1], ActivePanel?.CurrentDirectory, selectedPath,
            InactivePanel?.CurrentDirectory, allSelected);
        var result = await RunShellCommandAsync(expanded, ActivePanel?.CurrentDirectory);
        await OpenReportAsync("user-command", $"Command: {entry[0]}\n\n{result}");
        Execute(ActivePanel?.RefreshCommand);
    }

    // %P = current directory with trailing separator, %N = selected name, %S = selected full path,
    // %T = target directory with trailing separator, %L = all selected paths (quoted), %% = literal percent.
    public static string ExpandUserCommandPlaceholders(string command, string directory, string selectedPath,
        string targetDirectory = null, IEnumerable<string> selectedPaths = null)
    {
        var target = string.IsNullOrEmpty(targetDirectory)
            ? string.Empty
            : targetDirectory.EndsWith(Path.DirectorySeparatorChar) ? targetDirectory : targetDirectory + Path.DirectorySeparatorChar;
        var list = string.Join(' ', (selectedPaths ?? Array.Empty<string>()).Select(path => "\"" + path + "\""));
        var parent = string.IsNullOrEmpty(directory)
            ? string.Empty
            : directory.EndsWith(Path.DirectorySeparatorChar) ? directory : directory + Path.DirectorySeparatorChar;
        var name = string.IsNullOrEmpty(selectedPath) ? string.Empty : Path.GetFileName(selectedPath.TrimEnd('\\', '/'));
        return Regex.Replace(command ?? string.Empty, "%(?:([PNSTL])(?![A-Za-z0-9_])|(%))", match => match.Groups[1].Value switch
        {
            "T" => target,
            "L" => list,
            "P" => parent,
            "N" => name,
            "S" => selectedPath ?? string.Empty,
            _ => "%"
        });
    }

    private Task EditStartMenuAsync()
    {
        var path = EnsureTextConfiguration("user-commands.txt",
            "# RikerCommander user commands. One name|command entry per line.\n# Example:\n# terminal-here|echo Current directory is available as %CAM_DIR%/$CAM_DIR\n");
        _resourceOpeningService?.Open(path);
        return Task.CompletedTask;
    }

    private async Task ConfigureCustomColumnsAsync()
    {
        var pluginPath = EnsureTextConfiguration("plugins.txt", PluginsTemplate);
        var providers = CustomColumnProviderRegistry.Load(pluginPath);
        var providerTokens = providers
            .Select(provider => provider.ColumnToken)
            .ToArray();
        var allowed = "extension,size,date,comment" +
                      (providerTokens.Length == 0 ? string.Empty : "," + string.Join(',', providerTokens));
        var path = EnsureTextConfiguration("panel-columns.txt",
            "# Comma-separated columns for the active panel. Built-ins: extension,size,date,comment.\n" +
            "# Provider columns use content:<name> entries from plugins.txt; at most four are displayed.\n" +
            "extension,size,date\n");
        var saved = (await File.ReadAllLinesAsync(path))
            .FirstOrDefault(line => !string.IsNullOrWhiteSpace(line) && !line.TrimStart().StartsWith('#')) ??
                    "extension,size,date";
        var value = await PromptAsync("Custom columns",
            $"Enter comma-separated columns ({allowed}):", saved);
        if (string.IsNullOrWhiteSpace(value)) return;

        var columns = ParseColumns(value, providers).ToArray();
        if (columns.Length == 0)
        {
            await OpenReportAsync("custom-columns", $"No supported columns were entered. Allowed values: {allowed}.");
            return;
        }

        await File.WriteAllTextAsync(path,
            "# Comma-separated columns for the active panel. Built-ins: extension,size,date,comment.\n" +
            "# Provider columns use content:<name> entries from plugins.txt; at most four are displayed.\n" +
            string.Join(',', columns) + "\n", Encoding.UTF8);
        ActivePanel?.SetViewMode(PanelViewMode.Custom, columns);
    }

    private async Task ShowCustomViewModesAsync()
    {
        var path = EnsureTextConfiguration("view-modes.txt",
            CustomViewModeConfiguration.Header +
            "compact|extension,size|\n" +
            "review|date,comment|\n");
        var parameter = new CustomViewModesNavigationParameter(path, ActivePanel?.CurrentDirectory);
        var result = await _dialogService.ShowDialogAsync<CustomViewModesDialogResult, CustomViewModesNavigationParameter>(
            nameof(CustomViewModesDialogViewModel), parameter);
        if (result is not null)
        {
            ActivePanel?.SetViewMode(PanelViewMode.Custom, result.Columns);
        }
    }

    private Task ShowInternalAssociationsAsync()
    {
        var path = EnsureTextConfiguration("internal-associations.txt", AssociationsTemplate);
        var parameter = new InternalAssociationsNavigationParameter(path);
        return _dialogService.ShowDialogAsync(nameof(InternalAssociationsDialogViewModel), parameter);
    }

    private static IEnumerable<string> ParseColumns(
        string value,
        IEnumerable<CustomColumnProviderDefinition> providers)
    {
        var builtIns = new HashSet<string>(new[] {"extension", "size", "date", "comment"},
            StringComparer.OrdinalIgnoreCase);
        var providerByToken = (providers ?? Array.Empty<CustomColumnProviderDefinition>())
            .ToDictionary(provider => provider.ColumnToken, StringComparer.OrdinalIgnoreCase);
        var providerCount = 0;
        foreach (var column in (value ?? string.Empty)
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Distinct(StringComparer.OrdinalIgnoreCase))
        {
            if (builtIns.Contains(column))
            {
                yield return column.ToLowerInvariant();
                continue;
            }

            if (providerCount < CustomColumnProviderRegistry.MaximumVisibleColumns &&
                providerByToken.TryGetValue(column, out var provider))
            {
                yield return provider.ColumnToken;
                providerCount++;
            }
        }
    }

    private async Task OpenSettingsFilesAsync()
    {
        var settingsPath = GetApplicationSettingsFilePath(AppContext.BaseDirectory);
        if (!File.Exists(settingsPath))
        {
            await OpenReportAsync("settings-files", $"The active appsettings.json file could not be found:\n{settingsPath}");
            return;
        }

        _resourceOpeningService?.Open(settingsPath);
    }

    public static string GetApplicationSettingsFilePath(string applicationDirectory) =>
        Path.Combine(applicationDirectory ?? throw new ArgumentNullException(nameof(applicationDirectory)), "appsettings.json");

    private void OpenConfigurationEditor(string fileName, string template)
    {
        var path = EnsureTextConfiguration(fileName, template);
        _resourceOpeningService?.Open(path);
    }

    private const double ZoomStep = 0.1;
    private const string ZoomFileName = "zoom.txt";
    private const string BarsFileName = "view-bars.txt";

    public bool IsButtonBarVisible
    {
        get => GetBarVisible(ViewBar.ButtonBar);
        set => SetBarVisible(ViewBar.ButtonBar, value, nameof(IsButtonBarVisible));
    }

    public bool IsDriveBarVisible
    {
        get => GetBarVisible(ViewBar.DriveBar);
        set => SetBarVisible(ViewBar.DriveBar, value, nameof(IsDriveBarVisible));
    }

    public bool IsFavouritesBarVisible
    {
        get => GetBarVisible(ViewBar.FavouritesBar);
        set => SetBarVisible(ViewBar.FavouritesBar, value, nameof(IsFavouritesBarVisible));
    }

    public bool IsToolbarVisible
    {
        get => GetBarVisible(ViewBar.Toolbar);
        set => SetBarVisible(ViewBar.Toolbar, value, nameof(IsToolbarVisible));
    }

    public bool IsTabBarVisible
    {
        get => GetBarVisible(ViewBar.TabBar);
        set => SetBarVisible(ViewBar.TabBar, value, nameof(IsTabBarVisible));
    }

    public bool IsSelectionStatusBarVisible
    {
        get => GetBarVisible(ViewBar.SelectionStatusBar);
        set => SetBarVisible(ViewBar.SelectionStatusBar, value, nameof(IsSelectionStatusBarVisible));
    }

    public bool IsFunctionKeyBarVisible
    {
        get => GetBarVisible(ViewBar.FunctionKeyBar);
        set => SetBarVisible(ViewBar.FunctionKeyBar, value, nameof(IsFunctionKeyBarVisible));
    }

    public bool IsCommandLineVisible
    {
        get => GetBarVisible(ViewBar.CommandLine);
        set => SetBarVisible(ViewBar.CommandLine, value, nameof(IsCommandLineVisible));
    }

    private bool GetBarVisible(ViewBar bar) => _filesOperationsMediator?.IsBarVisible(bar) ?? true;

    private void SetBarVisible(ViewBar bar, bool visible, string propertyName)
    {
        if (_filesOperationsMediator is null || _filesOperationsMediator.IsBarVisible(bar) == visible)
        {
            return;
        }

        _filesOperationsMediator.SetBarVisible(bar, visible);
        this.RaisePropertyChanged(propertyName);
        SaveBars();
    }

    private void SaveBars()
    {
        try
        {
            var lines = Enum.GetValues<ViewBar>()
                .Select(bar => $"{bar}={GetBarVisible(bar).ToString().ToLowerInvariant()}");
            File.WriteAllLines(Path.Combine(GetRikerCommanderConfigurationDirectory(), BarsFileName), lines);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            if (_logger is not null)
            {
                Microsoft.Extensions.Logging.LoggerExtensions.LogWarning(_logger, exception, "Could not save bar visibility");
            }
        }
    }

    private void RestoreBars(string configurationDirectory)
    {
        if (_filesOperationsMediator is null)
        {
            return;
        }

        try
        {
            var path = Path.Combine(configurationDirectory, BarsFileName);
            if (!File.Exists(path))
            {
                return;
            }

            foreach (var line in File.ReadAllLines(path))
            {
                var parts = line.Split('=', 2);
                if (parts.Length == 2 && Enum.TryParse<ViewBar>(parts[0].Trim(), out var bar) &&
                    Enum.IsDefined(bar) && bool.TryParse(parts[1].Trim(), out var visible))
                {
                    _filesOperationsMediator.SetBarVisible(bar, visible);
                }
            }
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            if (_logger is not null)
            {
                Microsoft.Extensions.Logging.LoggerExtensions.LogWarning(_logger, exception, "Could not read bar visibility");
            }
        }

        foreach (var name in new[]
                 {
                     nameof(IsButtonBarVisible), nameof(IsDriveBarVisible), nameof(IsFavouritesBarVisible),
                     nameof(IsToolbarVisible), nameof(IsTabBarVisible), nameof(IsSelectionStatusBarVisible),
                     nameof(IsFunctionKeyBarVisible), nameof(IsCommandLineVisible)
                 })
        {
            this.RaisePropertyChanged(name);
        }
    }

    private void ChangeZoom(double delta)
    {
        if (_filesOperationsMediator is not null)
        {
            SetZoom(_filesOperationsMediator.ZoomLevel + delta);
        }
    }

    private void SetZoom(double zoomLevel)
    {
        if (_filesOperationsMediator is null)
        {
            return;
        }

        var previous = _filesOperationsMediator.ZoomLevel;
        _filesOperationsMediator.SetZoomLevel(zoomLevel);
        if (_filesOperationsMediator.ZoomLevel.Equals(previous))
        {
            return;
        }

        try
        {
            var path = Path.Combine(GetRikerCommanderConfigurationDirectory(), ZoomFileName);
            File.WriteAllText(path, _filesOperationsMediator.ZoomLevel.ToString(System.Globalization.CultureInfo.InvariantCulture));
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            if (_logger is not null)
            {
                Microsoft.Extensions.Logging.LoggerExtensions.LogWarning(_logger, exception, "Could not save zoom level");
            }
        }
    }

    private void RestoreZoom(string configurationDirectory)
    {
        try
        {
            var path = Path.Combine(configurationDirectory, ZoomFileName);
            if (File.Exists(path) &&
                double.TryParse(File.ReadAllText(path).Trim(), System.Globalization.NumberStyles.Float,
                    System.Globalization.CultureInfo.InvariantCulture, out var zoomLevel))
            {
                _filesOperationsMediator?.SetZoomLevel(zoomLevel);
            }
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            if (_logger is not null)
            {
                Microsoft.Extensions.Logging.LoggerExtensions.LogWarning(_logger, exception, "Could not read zoom level");
            }
        }
    }

    private async Task SaveSessionStateAsync(bool positionOnly)
    {
        var path = Path.Combine(GetRikerCommanderConfigurationDirectory(),
            positionOnly ? "panel-position.txt" : "session-state.txt");
        var lines = new List<string>
        {
            "# RikerCommander session state. Written atomically by the Configuration menu.",
            $"saved-utc={DateTime.UtcNow:O}",
            $"active-directory={ActivePanel?.CurrentDirectory ?? string.Empty}",
            $"target-directory={InactivePanel?.CurrentDirectory ?? string.Empty}"
        };
        var geometry = _windowPositionService?.Capture();
        if (geometry is not null)
        {
            lines.AddRange(WindowGeometrySerializer.ToLines(geometry));
        }
        if (!positionOnly)
        {
            lines.Add($"active-view={ActivePanel?.ViewMode.ToString() ?? PanelViewMode.Full.ToString()}");
            lines.Add($"target-view={InactivePanel?.ViewMode.ToString() ?? PanelViewMode.Full.ToString()}");
            lines.Add($"ftp-hidden={_showFtpHiddenFiles.ToString().ToLowerInvariant()}");
        }

        var temporary = path + ".tmp";
        await File.WriteAllLinesAsync(temporary, lines, Encoding.UTF8);
        File.Move(temporary, path, true);
        var reportName = positionOnly ? "save-position" : "save-settings";
        var stateDescription = positionOnly ? "panel position" : "session settings";
        await OpenReportAsync(reportName, $"Saved RikerCommander {stateDescription} to:\n{path}");
    }

    /// <summary>
    /// Restores the state written by Save position/Save settings.  MainWindow
    /// invokes this after both panels have been registered with the mediator.
    /// Invalid or unavailable directories are ignored independently.
    /// </summary>
    public async Task RestoreSessionStateAsync()
    {
        var configurationDirectory = GetRikerCommanderConfigurationDirectory();
        RestoreWindowGeometry(configurationDirectory);
        RestoreZoom(configurationDirectory);
        RestoreBars(configurationDirectory);
        var path = Path.Combine(configurationDirectory, "session-state.txt");
        if (!File.Exists(path))
        {
            path = Path.Combine(configurationDirectory, "panel-position.txt");
        }
        if (!File.Exists(path) || ActivePanel is null || InactivePanel is null)
        {
            return;
        }

        string[] stateLines;
        try
        {
            stateLines = await File.ReadAllLinesAsync(path);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            Microsoft.Extensions.Logging.LoggerExtensions.LogWarning(_logger, exception,
                "Could not read saved session state '{Path}'", path);
            return;
        }

        var values = stateLines
            .Where(line => !string.IsNullOrWhiteSpace(line) && !line.TrimStart().StartsWith('#'))
            .Select(line => line.Split('=', 2, StringSplitOptions.TrimEntries))
            .Where(parts => parts.Length == 2)
            .GroupBy(parts => parts[0], StringComparer.OrdinalIgnoreCase)
            .ToDictionary(group => group.Key, group => group.Last()[1], StringComparer.OrdinalIgnoreCase);

        if (values.TryGetValue("active-directory", out var activeDirectory) && Directory.Exists(activeDirectory))
        {
            ActivePanel.CurrentDirectory = activeDirectory;
        }
        if (values.TryGetValue("target-directory", out var targetDirectory) && Directory.Exists(targetDirectory))
        {
            InactivePanel.CurrentDirectory = targetDirectory;
        }
        if (values.TryGetValue("active-view", out var activeView) &&
            Enum.TryParse<PanelViewMode>(activeView, true, out var activeMode))
        {
            ActivePanel.SetViewMode(activeMode);
        }
        if (values.TryGetValue("target-view", out var targetView) &&
            Enum.TryParse<PanelViewMode>(targetView, true, out var targetMode))
        {
            InactivePanel.SetViewMode(targetMode);
        }
        if (values.TryGetValue("ftp-hidden", out var ftpHidden) && bool.TryParse(ftpHidden, out var showHidden))
        {
            _showFtpHiddenFiles = showHidden;
        }
    }

    private void RestoreWindowGeometry(string configurationDirectory)
    {
        if (_windowPositionService is null)
        {
            return;
        }

        // The most recently written state file with valid geometry wins.
        foreach (var file in new[] {"session-state.txt", "panel-position.txt"}
                     .Select(name => Path.Combine(configurationDirectory, name))
                     .Where(File.Exists)
                     .OrderByDescending(File.GetLastWriteTimeUtc))
        {
            try
            {
                var values = File.ReadAllLines(file)
                    .Where(line => !line.TrimStart().StartsWith('#'))
                    .Select(line => line.Split('=', 2, StringSplitOptions.TrimEntries))
                    .Where(parts => parts.Length == 2)
                    .GroupBy(parts => parts[0], StringComparer.OrdinalIgnoreCase)
                    .ToDictionary(group => group.Key, group => group.Last()[1], StringComparer.OrdinalIgnoreCase);
                if (WindowGeometrySerializer.TryParse(values, out var geometry))
                {
                    _windowPositionService.Restore(geometry);
                    return;
                }

                if (values.ContainsKey(WindowGeometrySerializer.XKey) ||
                    values.ContainsKey(WindowGeometrySerializer.WidthKey))
                {
                    Microsoft.Extensions.Logging.LoggerExtensions.LogWarning(_logger,
                        "Ignoring invalid saved window geometry in '{Path}'", file);
                }
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                Microsoft.Extensions.Logging.LoggerExtensions.LogWarning(_logger, exception,
                    "Could not read saved window geometry from '{Path}'", file);
            }
        }
    }

    public async Task RunCommandLineAsync(string command)
    {
        if (string.IsNullOrWhiteSpace(command))
        {
            return;
        }

        var directory = ActivePanel?.CurrentDirectory;
        if (!Directory.Exists(directory))
        {
            await OpenReportAsync("command-line",
                $"Command: {command}\n\nThe active panel has no local folder to run the command in. Nothing was started.");
            return;
        }

        if (!RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
        {
            await ExecuteConfiguredShellCommandAsync(command);
            return;
        }

        try
        {
            // /k keeps the console window open so the output can be read.
            var startInfo = new ProcessStartInfo("cmd.exe")
            {
                UseShellExecute = false,
                CreateNoWindow = false,
                WorkingDirectory = directory,
                Arguments = $"/d /s /k \"{command}\""
            };
            startInfo.Environment["CAM_DIR"] = directory;
            using var process = Process.Start(startInfo);
        }
        catch (Exception exception) when (exception is System.ComponentModel.Win32Exception or InvalidOperationException)
        {
            await OpenReportAsync("command-line", $"Command: {command}\n\nUnable to start cmd.exe: {exception.Message}");
        }
    }

    public async Task ExecuteConfiguredShellCommandAsync(string command, string label = null)
    {
        if (string.IsNullOrWhiteSpace(command))
        {
            return;
        }

        var result = await RunShellCommandAsync(command, ActivePanel?.CurrentDirectory);
        await OpenReportAsync("button-bar-command",
            $"Command: {label ?? command}\n\n{result}");
        Execute(ActivePanel?.RefreshCommand);
    }

    private static string EnsureTextConfiguration(string fileName, string initialContent)
    {
        var path = Path.Combine(GetRikerCommanderConfigurationDirectory(), fileName);
        if (!File.Exists(path))
        {
            File.WriteAllText(path, initialContent, Encoding.UTF8);
        }
        return path;
    }

    public static string GetRikerCommanderConfigurationDirectory()
    {
        string root;
        if (RuntimeInformation.IsOSPlatform(OSPlatform.Linux))
        {
            root = Environment.GetEnvironmentVariable("XDG_CONFIG_HOME");
            if (string.IsNullOrWhiteSpace(root))
            {
                var home = Environment.GetEnvironmentVariable("HOME");
                root = string.IsNullOrWhiteSpace(home)
                    ? Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData)
                    : Path.Combine(home, ".config");
            }
        }
        else
        {
            root = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
        }

        var directory = Path.Combine(string.IsNullOrWhiteSpace(root) ? AppContext.BaseDirectory : root, "RikerCommander");
        Directory.CreateDirectory(directory);
        return directory;
    }

    private static Task<string> RunShellCommandAsync(string command, string workingDirectory)
    {
        var shell = RuntimeInformation.IsOSPlatform(OSPlatform.Windows) ? "cmd.exe" : "/bin/sh";
        var arguments = RuntimeInformation.IsOSPlatform(OSPlatform.Windows)
            ? new[] {"/d", "/s", "/c", command}
            : new[] {"-lc", command};
        return RunProcessAsync(shell, arguments, workingDirectory);
    }

    private static async Task<string> RunProcessAsync(string fileName, IEnumerable<string> arguments, string workingDirectory = null)
    {
        var startInfo = new ProcessStartInfo(fileName)
        {
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            CreateNoWindow = true,
            WorkingDirectory = Directory.Exists(workingDirectory) ? workingDirectory : AppContext.BaseDirectory
        };
        foreach (var argument in arguments)
        {
            startInfo.ArgumentList.Add(argument);
        }
        startInfo.Environment["CAM_DIR"] = Directory.Exists(workingDirectory) ? workingDirectory : string.Empty;

        try
        {
            using var process = Process.Start(startInfo);
            if (process is null) return $"Unable to start {fileName}.";
            var outputTask = process.StandardOutput.ReadToEndAsync();
            var errorTask = process.StandardError.ReadToEndAsync();
            var exitTask = process.WaitForExitAsync();
            if (await Task.WhenAny(exitTask, Task.Delay(TimeSpan.FromMinutes(2))) != exitTask)
            {
                process.Kill(true);
                await process.WaitForExitAsync();
                return $"{fileName} timed out after two minutes and was stopped.";
            }
            var output = await outputTask;
            var error = await errorTask;
            return $"Exit code: {process.ExitCode}\n{output}{(string.IsNullOrWhiteSpace(error) ? string.Empty : "\nERROR:\n" + error)}";
        }
        catch (Exception exception)
        {
            return $"Unable to run {fileName}: {exception.Message}";
        }
    }

    private async Task OpenReportAsync(string prefix, string content)
    {
        var safePrefix = Regex.Replace(prefix, @"[^a-zA-Z0-9_-]", "-");
        var path = Path.Combine(Path.GetTempPath(), $"rikercommander-{safePrefix}-{DateTime.Now:yyyyMMdd-HHmmssfff}.txt");
        await File.WriteAllTextAsync(path, content ?? string.Empty, Encoding.UTF8);
        _resourceOpeningService?.Open(path);
    }

    private static void Execute(ICommand command)
    {
        if (command?.CanExecute(null) == true)
        {
            command.Execute(null);
        }
    }

    private Task ShowAboutDialogAsync() => _dialogService.ShowDialogAsync(nameof(AboutDialogViewModel));
    private Task ShowSettingsDialogAsync() => _dialogService.ShowDialogAsync(nameof(SettingsDialogViewModel));
}
