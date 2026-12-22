using System;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.IO;
using System.Threading.Tasks;
using System.Windows.Input;
using RikerCommander.Services.Abstractions;
using RikerCommander.ViewModels.Implementations.MainWindow;
using RikerCommander.ViewModels.Implementations.MainWindow.SizeTree;
using RikerCommander.ViewModels.Implementations.Dialogs;
using RikerCommander.ViewModels.Implementations.Menu;
using MenuController = RikerCommander.ViewModels.Implementations.Menu.MenuViewModel;
using RikerCommander.ViewModels.Interfaces;
using RikerCommander.ViewModels.Interfaces.MainWindow.Directories;
using RikerCommander.ViewModels.Interfaces.MainWindow.Drives;
using RikerCommander.ViewModels.Interfaces.MainWindow.FilePanels;
using RikerCommander.ViewModels.Interfaces.MainWindow.FilePanels.Tabs;
using RikerCommander.ViewModels.Interfaces.MainWindow.Operations;
using RikerCommander.ViewModels.Interfaces.MainWindow.OperationsStates;
using RikerCommander.ViewModels.Interfaces.Menu;
using RikerCommander.ViewModels.Services.Interfaces;
using ReactiveUI.Reactive;

namespace RikerCommander.ViewModels.Implementations;

public class MainWindowViewModel : ViewModelBase, IMainWindowViewModel
{
    private const int CommandLineHistoryLimit = 100;

    private readonly IFilesOperationsMediator _filesOperationsMediator;
    private readonly ISystemDialogService _systemDialogService;
    private string _commandLineText = string.Empty;
    private int _commandLineHistoryIndex = -1;
    private string _commandLineHistoryPendingText = string.Empty;

    public ITabsListViewModel ActiveTabsListViewModel =>
        _filesOperationsMediator.ActiveFilesPanelViewModel.TabsListViewModel;

    public IDirectorySelectorViewModel ActiveDirectorySelectorViewModel =>
        _filesOperationsMediator.ActiveFilesPanelViewModel.DirectorySelectorViewModel;

    public IFilesPanelViewModel ActiveFilesPanelViewModel =>
        _filesOperationsMediator.ActiveFilesPanelViewModel;

    public IOperationsViewModel OperationsViewModel { get; }

    public IFilesPanelViewModel LeftFilesPanelViewModel { get; }

    public IFilesPanelViewModel RightFilesPanelViewModel { get; }

    public IMenuViewModel MenuViewModel { get; }

    public IOperationsStateViewModel OperationsStateViewModel { get; }

    public ITopOperationsViewModel TopOperationsViewModel { get; }

    public IDrivesListViewModel DrivesListViewModel { get; }

    public IFavouriteDirectoriesListViewModel FavouriteDirectoriesListViewModel { get; }

    public QuickViewViewModel QuickViewViewModel { get; }

    public FtpRemotePanelViewModel RemotePanelViewModel => _filesOperationsMediator.RemotePanelViewModel;

    public bool ShowLeftQuickView => QuickViewViewModel.IsVisible &&
                                     ReferenceEquals(_filesOperationsMediator.InactiveFilesPanelViewModel,
                                         LeftFilesPanelViewModel);

    public bool ShowRightQuickView => QuickViewViewModel.IsVisible &&
                                      ReferenceEquals(_filesOperationsMediator.InactiveFilesPanelViewModel,
                                          RightFilesPanelViewModel);

    public bool ShowLeftRemotePanel => RemotePanelViewModel is not null && !ShowLeftSizeTree &&
                                       ReferenceEquals(_filesOperationsMediator.RemotePanelOwner,
                                           LeftFilesPanelViewModel);

    public bool ShowRightRemotePanel => RemotePanelViewModel is not null && !ShowRightSizeTree &&
                                        ReferenceEquals(_filesOperationsMediator.RemotePanelOwner,
                                            RightFilesPanelViewModel);

    public SizeTreeViewModel SizeTreeViewModel { get; }

    public bool ShowLeftSizeTree => SizeTreeViewModel.IsVisible &&
                                    ReferenceEquals(_filesOperationsMediator.InactiveFilesPanelViewModel,
                                        LeftFilesPanelViewModel);

    public bool ShowRightSizeTree => SizeTreeViewModel.IsVisible &&
                                     ReferenceEquals(_filesOperationsMediator.InactiveFilesPanelViewModel,
                                         RightFilesPanelViewModel);

    public bool ShowLeftFilesPanel => !ShowLeftQuickView && !ShowLeftRemotePanel && !ShowLeftSizeTree;

    public bool ShowRightFilesPanel => !ShowRightQuickView && !ShowRightRemotePanel && !ShowRightSizeTree;

    public bool ArePanelsVertical => _filesOperationsMediator.ArePanelsVertical;

    public bool IsSeparateTreeVisible => _filesOperationsMediator.IsSeparateTreeVisible;

    public bool IsTransferManagerVisible => _filesOperationsMediator.IsTransferManagerVisible;

    public double ZoomLevel => _filesOperationsMediator.ZoomLevel;

    public bool IsButtonBarVisible => _filesOperationsMediator.IsBarVisible(ViewBar.ButtonBar);

    public bool IsDriveBarVisible => _filesOperationsMediator.IsBarVisible(ViewBar.DriveBar);

    public bool IsFavouritesBarVisible => _filesOperationsMediator.IsBarVisible(ViewBar.FavouritesBar);

    public bool IsToolbarVisible => _filesOperationsMediator.IsBarVisible(ViewBar.Toolbar);

    public bool IsTabBarVisible => _filesOperationsMediator.IsBarVisible(ViewBar.TabBar);

    public bool IsSelectionStatusBarVisible => _filesOperationsMediator.IsBarVisible(ViewBar.SelectionStatusBar);

    public bool IsFunctionKeyBarVisible => _filesOperationsMediator.IsBarVisible(ViewBar.FunctionKeyBar);

    public bool IsPlacesRowVisible => IsDriveBarVisible || IsFavouritesBarVisible || IsToolbarVisible;

    public bool IsCommandLineVisible => _filesOperationsMediator.IsBarVisible(ViewBar.CommandLine);

    public string CommandLinePrompt => (ActiveFilesPanelViewModel?.CurrentDirectory ?? string.Empty) + ">";

    public string CommandLineText
    {
        get => _commandLineText;
        set => this.RaiseAndSetIfChanged(ref _commandLineText, value);
    }

    public ICommand RunCommandLineCommand { get; }

    public ICommand ClearCommandLineCommand { get; }

    public ICommand CommandLineHistoryPreviousCommand { get; }

    public ICommand CommandLineHistoryNextCommand { get; }

    public ICommand ClearCommandLineHistoryCommand { get; }

    public ICommand BrowseCommandLineCommand { get; }

    public ObservableCollection<string> CommandLineHistory { get; } = new();

    public string CommandLineDisabledReason => ActiveFilesPanelViewModel?.HasVirtualPanel == true
        ? "The active panel is a provider, remote or archive view with no local folder, so the command line is disabled."
        : "Run a command in the active panel folder (Enter). Esc clears. Up/Down recall history.";

    public ObservableCollection<DirectoryTreeNodeViewModel> DirectoryTreeRoots { get; } = new();

    public ICommand SearchCommand { get; }

    public ICommand SwitchPanelCommand { get; }

    public ICommand FocusDirectorySelectorCommand { get; }

    public MainWindowViewModel(
        IFilesOperationsMediator filesOperationsMediator,
        IOperationsViewModel operationsViewModel,
        IFilesPanelViewModel leftFilesPanelViewModel,
        IFilesPanelViewModel rightFilesPanelViewModel,
        IMenuViewModel menuViewModel,
        IOperationsStateViewModel operationsStateViewModel,
        ITopOperationsViewModel topOperationsViewModel,
        IDrivesListViewModel drivesListViewModel,
        IFavouriteDirectoriesListViewModel favouriteDirectoriesListViewModel,
        IFileViewerService fileViewerService,
        ISystemDialogService systemDialogService = null)
    {
        _filesOperationsMediator = filesOperationsMediator;
        _systemDialogService = systemDialogService;

        OperationsViewModel = operationsViewModel;
        LeftFilesPanelViewModel = leftFilesPanelViewModel;
        RightFilesPanelViewModel = rightFilesPanelViewModel;
        MenuViewModel = menuViewModel;
        OperationsStateViewModel = operationsStateViewModel;
        TopOperationsViewModel = topOperationsViewModel;
        DrivesListViewModel = drivesListViewModel;
        FavouriteDirectoriesListViewModel = favouriteDirectoriesListViewModel;
        QuickViewViewModel = new QuickViewViewModel(filesOperationsMediator, fileViewerService);
        SizeTreeViewModel = new SizeTreeViewModel(filesOperationsMediator);

        SearchCommand = ReactiveCommand.Create(Search);
        SwitchPanelCommand = ReactiveCommand.Create(SwitchPanel);
        FocusDirectorySelectorCommand = ReactiveCommand.Create(FocusDirectorySelector);
        RunCommandLineCommand = ReactiveCommand.CreateFromTask(RunCommandLineAsync);
        ClearCommandLineCommand = ReactiveCommand.Create(() => { CommandLineText = string.Empty; });
        CommandLineHistoryPreviousCommand = ReactiveCommand.Create(NavigateCommandLineHistoryPrevious);
        CommandLineHistoryNextCommand = ReactiveCommand.Create(NavigateCommandLineHistoryNext);
        ClearCommandLineHistoryCommand = ReactiveCommand.Create(ClearCommandLineHistory);
        BrowseCommandLineCommand = ReactiveCommand.CreateFromTask(BrowseCommandLineAsync);

        LoadCommandLineHistory();

        filesOperationsMediator.Register(leftFilesPanelViewModel, rightFilesPanelViewModel);
        filesOperationsMediator.ActiveFilesPanelChanged += FilesOperationsMediatorOnActiveFilesPanelChanged;
        filesOperationsMediator.PanelLayoutChanged += FilesOperationsMediatorOnPanelLayoutChanged;
        filesOperationsMediator.RemotePanelChanged += FilesOperationsMediatorOnRemotePanelChanged;
        leftFilesPanelViewModel.CurrentDirectoryChanged += FilesPanelOnCurrentDirectoryChanged;
        rightFilesPanelViewModel.CurrentDirectoryChanged += FilesPanelOnCurrentDirectoryChanged;
        QuickViewViewModel.PropertyChanged += QuickViewViewModelOnPropertyChanged;
        SizeTreeViewModel.PropertyChanged += QuickViewViewModelOnPropertyChanged;
    }

    private void Search() => _filesOperationsMediator.ToggleSearchPanelVisibility();

    private void SwitchPanel() => _filesOperationsMediator.InactiveFilesPanelViewModel.Activate();

    private void FocusDirectorySelector() => ActiveDirectorySelectorViewModel.Activate();

    private async Task RunCommandLineAsync()
    {
        var command = CommandLineText;
        if (string.IsNullOrWhiteSpace(command) || ActiveFilesPanelViewModel?.HasVirtualPanel == true)
        {
            return;
        }

        var trimmed = command.Trim();
        CommandLineText = string.Empty;
        AddToCommandLineHistory(trimmed);
        await MenuViewModel.RunCommandLineAsync(trimmed);
    }

    private void AddToCommandLineHistory(string command)
    {
        CommandLineHistory.Remove(command);
        CommandLineHistory.Add(command);
        while (CommandLineHistory.Count > CommandLineHistoryLimit)
        {
            CommandLineHistory.RemoveAt(0);
        }

        _commandLineHistoryIndex = -1;
        _commandLineHistoryPendingText = string.Empty;
        SaveCommandLineHistory();
    }

    private void NavigateCommandLineHistoryPrevious()
    {
        if (CommandLineHistory.Count == 0)
        {
            return;
        }

        if (_commandLineHistoryIndex == -1)
        {
            _commandLineHistoryPendingText = CommandLineText;
            _commandLineHistoryIndex = CommandLineHistory.Count - 1;
        }
        else if (_commandLineHistoryIndex > 0)
        {
            _commandLineHistoryIndex--;
        }

        CommandLineText = CommandLineHistory[_commandLineHistoryIndex];
    }

    private void NavigateCommandLineHistoryNext()
    {
        if (_commandLineHistoryIndex == -1)
        {
            return;
        }

        if (_commandLineHistoryIndex >= CommandLineHistory.Count - 1)
        {
            _commandLineHistoryIndex = -1;
            CommandLineText = _commandLineHistoryPendingText;
            _commandLineHistoryPendingText = string.Empty;
            return;
        }

        _commandLineHistoryIndex++;
        CommandLineText = CommandLineHistory[_commandLineHistoryIndex];
    }

    private void ClearCommandLineHistory()
    {
        CommandLineHistory.Clear();
        _commandLineHistoryIndex = -1;
        _commandLineHistoryPendingText = string.Empty;
        SaveCommandLineHistory();
    }

    private async Task BrowseCommandLineAsync()
    {
        if (_systemDialogService is null || ActiveFilesPanelViewModel?.HasVirtualPanel == true)
        {
            return;
        }

        var selected = await _systemDialogService.GetDirectoryAsync(ActiveFilesPanelViewModel?.CurrentDirectory);
        if (string.IsNullOrWhiteSpace(selected))
        {
            return;
        }

        var quoted = selected.Contains(' ') ? $"\"{selected}\"" : selected;
        CommandLineText = string.IsNullOrEmpty(CommandLineText)
            ? quoted
            : CommandLineText.TrimEnd() + " " + quoted;
    }

    private static string CommandLineHistoryFilePath =>
        Path.Combine(MenuController.GetRikerCommanderConfigurationDirectory(), "command-line-history.txt");

    private void LoadCommandLineHistory()
    {
        try
        {
            var path = CommandLineHistoryFilePath;
            if (!File.Exists(path))
            {
                return;
            }

            foreach (var line in File.ReadAllLines(path))
            {
                if (!string.IsNullOrWhiteSpace(line))
                {
                    CommandLineHistory.Add(line);
                }
            }
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            // A missing or locked history file must never prevent the command line from working.
        }
    }

    private void SaveCommandLineHistory()
    {
        try
        {
            File.WriteAllLines(CommandLineHistoryFilePath, CommandLineHistory);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            // Persistence is best-effort; history still works for the current session.
        }
    }

    private void FilesOperationsMediatorOnActiveFilesPanelChanged(object sender, EventArgs e)
    {
        this.RaisePropertyChanged(nameof(ActiveTabsListViewModel));
        this.RaisePropertyChanged(nameof(ActiveDirectorySelectorViewModel));
        this.RaisePropertyChanged(nameof(ActiveFilesPanelViewModel));
        this.RaisePropertyChanged(nameof(CommandLinePrompt));
        this.RaisePropertyChanged(nameof(CommandLineDisabledReason));
        RefreshDirectoryTree();
        RaiseQuickViewLayoutProperties();
    }

    private void QuickViewViewModelOnPropertyChanged(object sender, PropertyChangedEventArgs eventArgs)
    {
        if (eventArgs.PropertyName is nameof(QuickViewViewModel.IsVisible) or nameof(SizeTreeViewModel.IsVisible))
        {
            RaiseQuickViewLayoutProperties();
        }
    }

    private void FilesOperationsMediatorOnPanelLayoutChanged(object sender, EventArgs eventArgs)
    {
        this.RaisePropertyChanged(nameof(ArePanelsVertical));
        this.RaisePropertyChanged(nameof(IsSeparateTreeVisible));
        this.RaisePropertyChanged(nameof(IsTransferManagerVisible));
        this.RaisePropertyChanged(nameof(ZoomLevel));
        this.RaisePropertyChanged(nameof(IsButtonBarVisible));
        this.RaisePropertyChanged(nameof(IsDriveBarVisible));
        this.RaisePropertyChanged(nameof(IsFavouritesBarVisible));
        this.RaisePropertyChanged(nameof(IsToolbarVisible));
        this.RaisePropertyChanged(nameof(IsTabBarVisible));
        this.RaisePropertyChanged(nameof(IsSelectionStatusBarVisible));
        this.RaisePropertyChanged(nameof(IsFunctionKeyBarVisible));
        this.RaisePropertyChanged(nameof(IsPlacesRowVisible));
        this.RaisePropertyChanged(nameof(IsCommandLineVisible));
        RefreshDirectoryTree();
    }

    private void FilesOperationsMediatorOnRemotePanelChanged(object sender, EventArgs eventArgs)
    {
        this.RaisePropertyChanged(nameof(RemotePanelViewModel));
        this.RaisePropertyChanged(nameof(ShowLeftRemotePanel));
        this.RaisePropertyChanged(nameof(ShowRightRemotePanel));
        this.RaisePropertyChanged(nameof(CommandLineDisabledReason));
        RaiseQuickViewLayoutProperties();
    }

    private void FilesPanelOnCurrentDirectoryChanged(object sender, EventArgs eventArgs)
    {
        if (sender is IFilesPanelViewModel panel)
        {
            ApplyAutomaticViewMode(panel);
            DrivesListViewModel.SetDirectories(new[]
            {
                LeftFilesPanelViewModel.CurrentDirectory,
                RightFilesPanelViewModel.CurrentDirectory
            });
        }

        if (ReferenceEquals(sender, ActiveFilesPanelViewModel))
        {
            this.RaisePropertyChanged(nameof(CommandLinePrompt));
            this.RaisePropertyChanged(nameof(CommandLineDisabledReason));
            RefreshDirectoryTree();
        }
    }

    private static void ApplyAutomaticViewMode(IFilesPanelViewModel panel)
    {
        if (panel is null || string.IsNullOrWhiteSpace(panel.CurrentDirectory))
        {
            return;
        }

        try
        {
            var path = Path.Combine(MenuController.GetRikerCommanderConfigurationDirectory(), "view-modes.txt");
            var mode = CustomViewModeConfiguration.FindAutomaticMode(
                CustomViewModeConfiguration.Load(path), panel.CurrentDirectory);
            if (mode is not null)
            {
                panel.SetViewMode(PanelViewMode.Custom, mode.Columns);
            }
        }
        catch (IOException)
        {
            // A concurrently saved view-mode file will be considered on the next navigation.
        }
        catch (UnauthorizedAccessException)
        {
            // Configuration access must never prevent panel navigation.
        }
    }

    private void RefreshDirectoryTree()
    {
        if (!IsSeparateTreeVisible)
        {
            return;
        }

        var directory = ActiveFilesPanelViewModel?.CurrentDirectory;
        if (string.IsNullOrWhiteSpace(directory) || !Directory.Exists(directory))
        {
            DirectoryTreeRoots.Clear();
            return;
        }

        var root = Path.GetPathRoot(Path.GetFullPath(directory));
        if (string.IsNullOrWhiteSpace(root) || !Directory.Exists(root))
        {
            root = directory;
        }

        var fullRoot = Path.GetFullPath(root);
        if (DirectoryTreeRoots.Count == 1 &&
            string.Equals(DirectoryTreeRoots[0].FullPath, fullRoot, StringComparison.OrdinalIgnoreCase))
        {
            DirectoryTreeRoots[0].ExpandTo(directory);
            return;
        }

        DirectoryTreeRoots.Clear();
        var rootNode = new DirectoryTreeNodeViewModel(fullRoot, _filesOperationsMediator);
        DirectoryTreeRoots.Add(rootNode);
        rootNode.ExpandTo(directory);
    }

    private void RaiseQuickViewLayoutProperties()
    {
        this.RaisePropertyChanged(nameof(ShowLeftQuickView));
        this.RaisePropertyChanged(nameof(ShowRightQuickView));
        this.RaisePropertyChanged(nameof(ShowLeftSizeTree));
        this.RaisePropertyChanged(nameof(ShowRightSizeTree));
        this.RaisePropertyChanged(nameof(ShowLeftRemotePanel));
        this.RaisePropertyChanged(nameof(ShowRightRemotePanel));
        this.RaisePropertyChanged(nameof(ShowLeftFilesPanel));
        this.RaisePropertyChanged(nameof(ShowRightFilesPanel));
    }
}