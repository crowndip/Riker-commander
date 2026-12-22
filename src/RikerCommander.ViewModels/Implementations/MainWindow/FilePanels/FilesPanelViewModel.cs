using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Input;
using RikerCommander.Avalonia.Interfaces;
using RikerCommander.Extensions;
using RikerCommander.Services.Abstractions;
using RikerCommander.Services.Abstractions.Models;
using RikerCommander.Services.Abstractions.Models.Enums;
using RikerCommander.Services.Abstractions.Models.EventArgs;
using RikerCommander.Services.Abstractions.Models.MultiRename;
using RikerCommander.Services.Abstractions.RecursiveSearch;
using RikerCommander.Services.Abstractions.Specifications;
using RikerCommander.ViewModels.Factories.Interfaces;
using RikerCommander.ViewModels.Implementations.MainWindow.FilePanels.Nodes;
using RikerCommander.ViewModels.Implementations.MainWindow;
using RikerCommander.ViewModels.Implementations.Dialogs;
using RikerCommander.ViewModels.Implementations.Menu;
using RikerCommander.ViewModels.Implementations.Dialogs.NavigationParameters;
using RikerCommander.ViewModels.Implementations.Dialogs.Results;
using RikerCommander.ViewModels.Interfaces.MainWindow.FilePanels;
using RikerCommander.ViewModels.Interfaces.MainWindow.FilePanels.Nodes;
using RikerCommander.ViewModels.Interfaces.MainWindow.FilePanels.Tabs;
using RikerCommander.ViewModels.Interfaces.MainWindow.Operations;
using RikerCommander.ViewModels.Services.Interfaces;
using DynamicData;
using Microsoft.Extensions.Logging;
using ReactiveUI.Binding.Reactive;
using ReactiveUI.Reactive;
using ReactiveUI.SourceGenerators;

namespace RikerCommander.ViewModels.Implementations.MainWindow.FilePanels;

public partial class FilesPanelViewModel : ViewModelBase, IFilesPanelViewModel
{
    private readonly IFileService _fileService;
    private readonly IDirectoryService _directoryService;
    private readonly INodesSelectionService _nodesSelectionService;
    private readonly INodeService _nodeService;
    private readonly IFileSystemNodeViewModelFactory _fileSystemNodeViewModelFactory;
    private readonly IFileSystemWatchingService _fileSystemWatchingService;
    private readonly IApplicationDispatcher _applicationDispatcher;
    private readonly IFileSizeFormatter _fileSizeFormatter;
    private readonly IFileSystemNodeViewModelComparerFactory _comparerFactory;
    private readonly IRecursiveSearchService _recursiveSearchService;
    private readonly IFilePanelDirectoryObserver _filePanelDirectoryObserver;
    private readonly IPermissionsService _permissionsService;
    private readonly IDialogService _dialogService;
    private readonly ILogger _logger;

    private readonly ObservableCollection<IFileSystemNodeViewModel> _fileSystemNodes;
    private readonly ObservableCollection<IFileSystemNodeViewModel> _selectedFileSystemNodes;

    private CancellationTokenSource _cancellationTokenSource;
    private CancellationTokenSource _customColumnCancellationTokenSource;
    private readonly SemaphoreSlim _customColumnProviderGate = new(4, 4);
    private string _currentDirectory;
    private INodeSpecification _specification;
    private IReadOnlyList<string> _savedSelection = Array.Empty<string>();
    private PanelViewMode _viewMode = PanelViewMode.Full;
    private HashSet<string> _customColumns = new(StringComparer.OrdinalIgnoreCase);
    private IReadOnlyList<CustomColumnProviderDefinition> _customColumnProviders =
        Array.Empty<CustomColumnProviderDefinition>();
    private HashSet<string> _visiblePathsFilter;
    private bool _showProgramsOnly;
    private long _reloadVersion;
    private long _navigationVersion;
    private bool _isInitialized;
    private Task _initializationTask;
    private IVirtualPanelViewModel _virtualPanel;

    public IVirtualPanelViewModel VirtualPanel
    {
        get => _virtualPanel;
        set
        {
            if (ReferenceEquals(_virtualPanel, value))
            {
                return;
            }
            _virtualPanel?.Cancel();
            this.RaiseAndSetIfChanged(ref _virtualPanel, value);
            this.RaisePropertyChanged(nameof(HasVirtualPanel));
        }
    }

    public bool HasVirtualPanel => VirtualPanel is not null;

    private IEnumerable<IFileViewModel> SelectedFiles => _selectedFileSystemNodes.OfType<IFileViewModel>();

    private IEnumerable<IDirectoryViewModel> SelectedDirectories => _selectedFileSystemNodes.OfType<IDirectoryViewModel>();

    public DirectoryModel ParentDirectory => !_isInitialized || CurrentDirectory is null
        ? null
        : _directoryService.GetParentDirectory(CurrentDirectory);

    public ITabViewModel SelectedTab => TabsListViewModel.SelectedTab;

    public ISearchViewModel SearchViewModel { get; }

    public ITabsListViewModel TabsListViewModel { get; }

    public IOperationsViewModel OperationsViewModel { get; }

    public IDirectorySelectorViewModel DirectorySelectorViewModel { get; }

    public IDragAndDropOperationsMediator DragAndDropOperationsMediator { get; }

    public IClipboardOperationsViewModel ClipboardOperationsViewModel { get; }

    public bool IsActive => SelectedTab.IsGloballyActive;

    public IEnumerable<IFileSystemNodeViewModel> FileSystemNodes => _fileSystemNodes;

    public IEnumerable<IFileSystemNodeViewModel> DirectoryNodes => _fileSystemNodes
        .OfType<IDirectoryViewModel>()
        .Where(directory => !directory.IsParentDirectory)
        .Cast<IFileSystemNodeViewModel>()
        .ToArray();

    public IList<IFileSystemNodeViewModel> SelectedFileSystemNodes => _selectedFileSystemNodes;

    [Reactive(SetModifier = AccessModifier.Private)] private IFileSystemNodeViewModel _currentNode;

    private IFileSystemNodeViewModel _focusedNode;
    public IFileSystemNodeViewModel FocusedNode
    {
        get => _focusedNode;
        set
        {
            if (ReferenceEquals(_focusedNode, value)) return;
            if (_focusedNode is not null) _focusedNode.IsCursor = false;
            this.RaiseAndSetIfChanged(ref _focusedNode, value);
            if (_focusedNode is not null) _focusedNode.IsCursor = true;
            this.RaisePropertyChanged(nameof(CanMultiRename));
            this.RaisePropertyChanged(nameof(CanChecksum));
            this.RaisePropertyChanged(nameof(CanViewFile));
        }
    }

    private IEnumerable<IFileSystemNodeViewModel> OperationNodes => _selectedFileSystemNodes.Any()
        ? _selectedFileSystemNodes
        : FocusedNode is not null && FocusedNode is not IDirectoryViewModel {IsParentDirectory: true}
            ? new[] {FocusedNode}
            : Array.Empty<IFileSystemNodeViewModel>();

    public bool AreAnyFileSystemNodesSelected => _selectedFileSystemNodes.Any();

    public int SelectedFilesCount => SelectedFiles.Count();

    public int SelectedDirectoriesCount => SelectedDirectories.Count();

    public string SelectedFilesSize => _fileSizeFormatter.GetFormattedSize(SelectedFiles.Sum(f => f.Size));

    public int TotalFilesCount => _fileSystemNodes.OfType<IFileViewModel>().Count();

    public int TotalDirectoriesCount => _fileSystemNodes.OfType<IDirectoryViewModel>()
        .Count(directory => !directory.IsParentDirectory);

    public string TotalFilesSize => _fileSizeFormatter.GetFormattedSize(
        _fileSystemNodes.OfType<IFileViewModel>().Sum(file => file.Size));

    public string CurrentDirectory
    {
        get => _isInitialized ? _currentDirectory : _filePanelDirectoryObserver.CurrentDirectory;
        set => _filePanelDirectoryObserver.CurrentDirectory = value;
    }

    public PanelViewMode ViewMode => _viewMode;

    public bool IsBriefView => _viewMode == PanelViewMode.Brief;

    public bool ShowExtensionColumn => _viewMode == PanelViewMode.Full ||
                                       _viewMode == PanelViewMode.Custom && _customColumns.Contains("extension");

    public bool ShowSizeColumn => _viewMode == PanelViewMode.Full ||
                                  _viewMode == PanelViewMode.Custom && _customColumns.Contains("size");

    public bool ShowDateColumn => _viewMode == PanelViewMode.Full ||
                                  _viewMode == PanelViewMode.Custom && _customColumns.Contains("date");

    public bool ShowCommentColumn => _viewMode == PanelViewMode.Comments ||
                                     _viewMode == PanelViewMode.Custom && _customColumns.Contains("comment");

    public bool ShowCustomColumn1 => _viewMode == PanelViewMode.Custom && _customColumnProviders.Count > 0;

    public bool ShowCustomColumn2 => _viewMode == PanelViewMode.Custom && _customColumnProviders.Count > 1;

    public bool ShowCustomColumn3 => _viewMode == PanelViewMode.Custom && _customColumnProviders.Count > 2;

    public bool ShowCustomColumn4 => _viewMode == PanelViewMode.Custom && _customColumnProviders.Count > 3;

    public string CustomColumn1Header => GetCustomColumnHeader(0);

    public string CustomColumn2Header => GetCustomColumnHeader(1);

    public string CustomColumn3Header => GetCustomColumnHeader(2);

    public string CustomColumn4Header => GetCustomColumnHeader(3);

    public bool IsThumbnailView => _viewMode == PanelViewMode.Thumbnails;

    public bool IsSelectedFilesView => _visiblePathsFilter is not null;

    public double PanelRowHeight => _viewMode == PanelViewMode.Thumbnails ? 72 : 24;

    private int _longestNodeNameLength;
    private double _briefColumnWidth = CalculateBriefColumnWidth(0);

    public double BriefColumnWidth => _briefColumnWidth;

    [Reactive(SetModifier = AccessModifier.Private)] private bool _isLoading;

    [Reactive(SetModifier = AccessModifier.Private)] private string _navigationError;

    public bool HasNavigationError => !string.IsNullOrWhiteSpace(NavigationError);

    public event EventHandler<EventArgs> Activated;

    public event EventHandler<EventArgs> Deactivated;

    public event EventHandler<EventArgs> CurrentDirectoryChanged;

    public event EventHandler<SelectionAddedEventArgs> SelectionAdded;

    public event EventHandler<SelectionRemovedEventArgs> SelectionRemoved;

    public ICommand ActivateCommand { get; }

    public ICommand RefreshCommand { get; }

    public ICommand GoToParentDirectoryCommand { get; }

    public ICommand SortFilesCommand { get; }

    public ICommand SelectAllCommand { get; }

    public ICommand UnselectAllCommand { get; }

    public ICommand InvertSelectionCommand { get; }

    public ICommand SelectByExtensionCommand { get; }

    public ICommand SaveSelectionCommand { get; }

    public ICommand RestoreSelectionCommand { get; }

    public ICommand GoToRootDirectoryCommand { get; }

    public ICommand ToggleBranchViewCommand { get; }

    public ICommand ShowAllFilesCommand { get; }

    public ICommand ShowProgramsOnlyCommand { get; }

    public ICommand ShowSelectedFilesOnlyCommand { get; }

    public ICommand ReverseSortOrderCommand { get; }

    public ICommand MultiRenameCommand { get; }

    public ICommand ChecksumCommand { get; }

    public ICommand ViewFileCommand { get; }

    public FilesPanelViewModel(
        IFileService fileService,
        IDirectoryService directoryService,
        INodesSelectionService nodesSelectionService,
        INodeService nodeService,
        IFileSystemNodeViewModelFactory fileSystemNodeViewModelFactory,
        IFileSystemWatchingService fileSystemWatchingService,
        IApplicationDispatcher applicationDispatcher,
        IFileSizeFormatter fileSizeFormatter,
        IFileSystemNodeViewModelComparerFactory comparerFactory,
        IRecursiveSearchService recursiveSearchService,
        IFilePanelDirectoryObserver filePanelDirectoryObserver,
        IPermissionsService permissionsService,
        IDialogService dialogService,
        ILogger logger,
        ISearchViewModel searchViewModel,
        ITabsListViewModel tabsListViewModel,
        IOperationsViewModel operationsViewModel,
        IDirectorySelectorViewModel directorySelectorViewModel,
        IDragAndDropOperationsMediator dragAndDropOperationsMediator,
        IClipboardOperationsViewModel clipboardOperationsViewModel,
        bool deferInitialization = false)
    {
        _fileService = fileService;
        _directoryService = directoryService;
        _nodesSelectionService = nodesSelectionService;
        _nodeService = nodeService;
        _fileSystemNodeViewModelFactory = fileSystemNodeViewModelFactory;
        _fileSystemWatchingService = fileSystemWatchingService;
        _applicationDispatcher = applicationDispatcher;
        _fileSizeFormatter = fileSizeFormatter;
        _comparerFactory = comparerFactory;
        _recursiveSearchService = recursiveSearchService;
        _filePanelDirectoryObserver = filePanelDirectoryObserver;
        _permissionsService = permissionsService;
        _dialogService = dialogService;
        _logger = logger;

        SearchViewModel = searchViewModel;
        TabsListViewModel = tabsListViewModel;
        OperationsViewModel = operationsViewModel;
        DirectorySelectorViewModel = directorySelectorViewModel;
        DragAndDropOperationsMediator = dragAndDropOperationsMediator;
        ClipboardOperationsViewModel = clipboardOperationsViewModel;

        _fileSystemNodes = new ObservableCollection<IFileSystemNodeViewModel>();
        _selectedFileSystemNodes = new ObservableCollection<IFileSystemNodeViewModel>();
        _selectedFileSystemNodes.CollectionChanged += SelectedNodesOnCollectionChanged;

        ActivateCommand = ReactiveCommand.Create(Activate);
        RefreshCommand = ReactiveCommand.CreateFromTask(ReloadFilesAsync);
        var canGoToParentDirectory = this.WhenAnyValue(vm => vm.ParentDirectory,
            (DirectoryModel dm) => dm is not null);
        GoToParentDirectoryCommand = ReactiveCommand.Create(GoToParentDirectory, canGoToParentDirectory);
        SortFilesCommand = ReactiveCommand.CreateFromTask<SortingMode>(SortFilesAsync);
        SelectAllCommand = ReactiveCommand.Create(SelectAll);
        UnselectAllCommand = ReactiveCommand.Create(UnselectAll);
        InvertSelectionCommand = ReactiveCommand.Create(() => InvertSelection(false));
        SelectByExtensionCommand = ReactiveCommand.Create(SelectByExtension);
        SaveSelectionCommand = ReactiveCommand.Create(SaveSelection);
        RestoreSelectionCommand = ReactiveCommand.Create(RestoreSelection);
        GoToRootDirectoryCommand = ReactiveCommand.Create(GoToRootDirectory);
        ToggleBranchViewCommand = ReactiveCommand.Create(ToggleBranchView);
        ShowAllFilesCommand = ReactiveCommand.Create(ShowAllFiles);
        ShowProgramsOnlyCommand = ReactiveCommand.Create(ShowProgramsOnly);
        ShowSelectedFilesOnlyCommand = ReactiveCommand.Create(ShowSelectedFilesOnly);
        ReverseSortOrderCommand = ReactiveCommand.Create(ReverseSortOrder);
        var canMultiRename = this.WhenAnyValue(viewModel => viewModel.CanMultiRename);
        MultiRenameCommand = ReactiveCommand.CreateFromTask(MultiRenameAsync, canMultiRename);
        var canChecksum = this.WhenAnyValue(viewModel => viewModel.CanChecksum);
        ChecksumCommand = ReactiveCommand.CreateFromTask(ShowChecksumDialogAsync, canChecksum);
        var canViewFile = this.WhenAnyValue(viewModel => viewModel.CanViewFile);
        ViewFileCommand = ReactiveCommand.CreateFromTask(ShowFileViewerAsync, canViewFile);

        SubscribeToEvents();
        if (!deferInitialization)
        {
            InitializeAsync().Forget();
        }
    }

    public Task InitializeAsync()
    {
        if (_initializationTask is not null)
        {
            return _initializationTask;
        }

        _isInitialized = true;
        return _initializationTask = UpdateStateAsync();
    }

    public void Activate()
    {
        Activated.Raise(this, EventArgs.Empty);

        SelectedTab.IsGloballyActive = true;
        _nodesSelectionService.UnselectNodes(_nodesSelectionService.SelectedNodes);
        _nodesSelectionService.SelectNodes(_selectedFileSystemNodes.Select(node => node.FullPath));
    }

    public void Deactivate()
    {
        _nodesSelectionService.UnselectNodes(_selectedFileSystemNodes.Select(node => node.FullPath));
        Deactivated.Raise(this, EventArgs.Empty);

        SelectedTab.IsGloballyActive = false;
    }

    public void SetViewMode(PanelViewMode mode, IEnumerable<string> customColumns = null)
    {
        _viewMode = mode;
        var orderedColumns = customColumns?
            .Where(column => !string.IsNullOrWhiteSpace(column))
            .Select(column => column.Trim())
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray() ?? Array.Empty<string>();
        _customColumns = orderedColumns.ToHashSet(StringComparer.OrdinalIgnoreCase);
        _customColumnProviders = mode == PanelViewMode.Custom
            ? CustomColumnProviderRegistry.Resolve(orderedColumns,
                CustomColumnProviderRegistry.Load(QuickViewProviderRegistry.GetDefaultPath()))
            : Array.Empty<CustomColumnProviderDefinition>();
        this.RaisePropertyChanged(nameof(ViewMode));
        this.RaisePropertyChanged(nameof(IsBriefView));
        this.RaisePropertyChanged(nameof(ShowExtensionColumn));
        this.RaisePropertyChanged(nameof(ShowSizeColumn));
        this.RaisePropertyChanged(nameof(ShowDateColumn));
        this.RaisePropertyChanged(nameof(ShowCommentColumn));
        this.RaisePropertyChanged(nameof(ShowCustomColumn1));
        this.RaisePropertyChanged(nameof(ShowCustomColumn2));
        this.RaisePropertyChanged(nameof(ShowCustomColumn3));
        this.RaisePropertyChanged(nameof(ShowCustomColumn4));
        this.RaisePropertyChanged(nameof(CustomColumn1Header));
        this.RaisePropertyChanged(nameof(CustomColumn2Header));
        this.RaisePropertyChanged(nameof(CustomColumn3Header));
        this.RaisePropertyChanged(nameof(CustomColumn4Header));
        this.RaisePropertyChanged(nameof(IsThumbnailView));
        this.RaisePropertyChanged(nameof(PanelRowHeight));

        foreach (var file in _fileSystemNodes.OfType<FileViewModel>())
        {
            if (_viewMode == PanelViewMode.Thumbnails)
            {
                file.LoadThumbnail();
            }
            else
            {
                file.ClearThumbnail();
            }
        }

        RestartCustomColumnLoading();
    }

    private string GetCustomColumnHeader(int index) =>
        index >= 0 && index < _customColumnProviders.Count
            ? _customColumnProviders[index].Name
            : string.Empty;

    private void RestartCustomColumnLoading()
    {
        _customColumnCancellationTokenSource?.Cancel();
        foreach (var node in _fileSystemNodes.OfType<FileSystemNodeViewModelBase>())
        {
            node.ClearCustomColumnValues();
        }

        _customColumnCancellationTokenSource = _viewMode == PanelViewMode.Custom &&
                                               _customColumnProviders.Count > 0
            ? new CancellationTokenSource()
            : null;
        if (_customColumnCancellationTokenSource is null)
        {
            return;
        }

        foreach (var file in _fileSystemNodes.OfType<FileViewModel>())
        {
            _ = LoadCustomColumnValuesAsync(file, _customColumnCancellationTokenSource.Token);
        }
    }

    private async Task LoadCustomColumnValuesAsync(FileViewModel file, CancellationToken cancellationToken)
    {
        var providers = _customColumnProviders.ToArray();
        try
        {
            for (var index = 0; index < providers.Length; index++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var provider = providers[index];
                if (!provider.Matches(file.FullPath))
                {
                    continue;
                }

                await _customColumnProviderGate.WaitAsync(cancellationToken);
                string value;
                try
                {
                    value = await CustomColumnProviderRunner.TryRunAsync(provider, file.FullPath, cancellationToken);
                }
                finally
                {
                    _customColumnProviderGate.Release();
                }

                cancellationToken.ThrowIfCancellationRequested();
                var slot = index;
                _applicationDispatcher.Dispatch(() =>
                {
                    if (!cancellationToken.IsCancellationRequested &&
                        slot < _customColumnProviders.Count &&
                        string.Equals(_customColumnProviders[slot].Name, provider.Name,
                            StringComparison.OrdinalIgnoreCase))
                    {
                        file.SetCustomColumnValue(slot, value);
                    }
                });
            }
        }
        catch (OperationCanceledException)
        {
            // Changing directory or display mode invalidates outstanding provider work.
        }
    }

    private async Task SortFilesAsync(SortingMode sortingMode)
    {
        var sortingViewModel = SelectedTab.SortingViewModel;
        if (sortingViewModel.SortingColumn == sortingMode)
        {
            sortingViewModel.ToggleSortingDirection();
        }
        else
        {
            sortingViewModel.SortingColumn = sortingMode;
        }

        await ReloadFilesAsync();
    }

    private IEnumerable<IFileSystemNodeViewModel> SelectableNodes => _fileSystemNodes
        .Where(node => node is not IDirectoryViewModel {IsParentDirectory: true});

    private void SelectAll()
    {
        SaveSelection();
        foreach (var node in SelectableNodes.Where(node => !CheckIfSelected(node.FullPath)).ToArray())
        {
            SelectNode(node.FullPath);
        }
    }

    private void UnselectAll()
    {
        SaveSelection();
        ClearSelection();
    }

    private void ClearSelection()
    {
        foreach (var node in _selectedFileSystemNodes.ToArray())
        {
            UnselectNode(node.FullPath);
        }

        // Marks whose node instances are no longer listed cannot be removed through the view; drop them directly.
        foreach (var node in _selectedFileSystemNodes.ToArray())
        {
            _selectedFileSystemNodes.Remove(node);
        }
    }

    public void SetSelectedPaths(IEnumerable<string> fullPaths) => SetSelectedPaths(fullPaths, savePreviousSelection: true);

    private void SetSelectedPaths(IEnumerable<string> fullPaths, bool savePreviousSelection)
    {
        var paths = (fullPaths ?? Array.Empty<string>()).ToHashSet(StringComparer.Ordinal);
        if (savePreviousSelection)
        {
            SaveSelection();
        }
        ClearSelection();
        foreach (var node in SelectableNodes.Where(node => paths.Contains(node.FullPath)).ToArray())
        {
            SelectNode(node.FullPath);
        }
    }

    public void InvertSelection(bool includeDirectories)
    {
        var selectedPaths = _selectedFileSystemNodes
            .Select(node => node.FullPath)
            .ToHashSet(StringComparer.Ordinal);

        // Apply the whole new set at once so the grid's visual selection stays in sync.
        var invertedPaths = SelectableNodes
            .Where(node => (includeDirectories || node is not IDirectoryViewModel)
                ? !selectedPaths.Contains(node.FullPath)
                : selectedPaths.Contains(node.FullPath))
            .Select(node => node.FullPath)
            .ToArray();
        SetSelectedPaths(invertedPaths);
    }

    private void SelectByExtension()
    {
        var referenceNode = FocusedNode ?? _selectedFileSystemNodes.FirstOrDefault();
        if (referenceNode is null || referenceNode is IDirectoryViewModel)
        {
            return;
        }

        SaveSelection();
        var extension = Path.GetExtension(referenceNode.FullName);
        foreach (var node in SelectableNodes
                     .Where(node => node is not IDirectoryViewModel &&
                                    string.Equals(Path.GetExtension(node.FullName), extension,
                                        StringComparison.OrdinalIgnoreCase))
                     .Where(node => !CheckIfSelected(node.FullPath))
                     .ToArray())
        {
            SelectNode(node.FullPath);
        }
    }

    private void SaveSelection() => _savedSelection = _selectedFileSystemNodes
        .Select(node => node.FullPath)
        .ToArray();

    private void RestoreSelection() => SetSelectedPaths(_savedSelection);

    private void GoToRootDirectory()
    {
        var root = Path.GetPathRoot(CurrentDirectory);
        if (!string.IsNullOrEmpty(root))
        {
            CurrentDirectory = root;
        }
    }

    private void ToggleBranchView()
    {
        var isBranchView = SearchViewModel.IsSearchEnabled &&
                           SearchViewModel.IsRecursiveSearchEnabled &&
                           string.IsNullOrEmpty(SearchViewModel.SearchText) &&
                           !SearchViewModel.IsRegexSearchEnabled;

        _visiblePathsFilter = null;
        _showProgramsOnly = false;
        this.RaisePropertyChanged(nameof(IsSelectedFilesView));

        SearchViewModel.SearchText = string.Empty;
        SearchViewModel.IsRegexSearchEnabled = false;
        SearchViewModel.IsSearchEnabled = !isBranchView;
        SearchViewModel.IsRecursiveSearchEnabled = !isBranchView;
    }

    private void ShowAllFiles()
    {
        _visiblePathsFilter = null;
        _showProgramsOnly = false;
        this.RaisePropertyChanged(nameof(IsSelectedFilesView));
        SearchViewModel.SearchText = string.Empty;
        SearchViewModel.IsRecursiveSearchEnabled = false;
        SearchViewModel.IsSearchEnabled = false;
        ReloadFilesAsync().Forget();
    }

    private void ShowProgramsOnly()
    {
        _visiblePathsFilter = null;
        _showProgramsOnly = true;
        SearchViewModel.SearchText = string.Empty;
        SearchViewModel.IsRecursiveSearchEnabled = false;
        SearchViewModel.IsSearchEnabled = false;
        this.RaisePropertyChanged(nameof(IsSelectedFilesView));
        ReloadFilesAsync().Forget();
    }

    private void ShowSelectedFilesOnly() => ShowOnlyPaths(_selectedFileSystemNodes
        .Where(node => node is not IDirectoryViewModel {IsParentDirectory: true})
        .Select(node => node.FullPath));

    public void ShowOnlyPaths(IEnumerable<string> fullPaths) => ShowOnlyPathsAsync(fullPaths).Forget();

    public Task ShowOnlyPathsAsync(IEnumerable<string> fullPaths)
    {
        _showProgramsOnly = false;
        _visiblePathsFilter = (fullPaths ?? Array.Empty<string>())
            .Where(path => !string.IsNullOrWhiteSpace(path))
            .Select(Path.GetFullPath)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        this.RaisePropertyChanged(nameof(IsSelectedFilesView));
        return ReloadFilesAsync();
    }

    public async Task ShowOnlyPathsAndSelectAsync(IEnumerable<string> visiblePaths, IEnumerable<string> selectedPaths)
    {
        var pathsToShow = (visiblePaths ?? Array.Empty<string>()).ToArray();
        var pathsToSelect = (selectedPaths ?? Array.Empty<string>()).ToArray();
        SaveSelection();
        if (pathsToShow.Any(IsNestedPath))
        {
            SearchViewModel.SearchText = string.Empty;
            SearchViewModel.IsSearchEnabled = true;
            SearchViewModel.IsRecursiveSearchEnabled = true;
        }

        await ShowOnlyPathsAsync(pathsToShow);
        SetSelectedPaths(pathsToSelect, savePreviousSelection: false);
    }

    private bool IsNestedPath(string path)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            return false;
        }

        var fullPath = Path.GetFullPath(path);
        var directory = Path.GetDirectoryName(fullPath);
        var currentDirectory = Path.GetFullPath(CurrentDirectory);
        var comparison = OperatingSystem.IsWindows()
            ? StringComparison.OrdinalIgnoreCase
            : StringComparison.Ordinal;
        return directory is not null &&
               !string.Equals(directory.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar),
                   currentDirectory.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar),
                   comparison);
    }

    private void ReverseSortOrder()
    {
        SelectedTab.SortingViewModel.ToggleSortingDirection();
        ReloadFilesAsync().Forget();
    }

    private void SubscribeToEvents()
    {
        TabsListViewModel.SelectedTabChanged += TabsListViewModelOnSelectedTabChanged;
        SearchViewModel.SearchSettingsChanged += SearchViewModelOnSearchSettingsChanged;
        _filePanelDirectoryObserver.CurrentDirectoryChanged += (_, _) => UpdateStateAsync().Forget();
        _selectedFileSystemNodes.CollectionChanged += SelectedFileSystemNodesOnCollectionChanged;

        _fileSystemWatchingService.NodeCreated += (_, args) =>
            ExecuteInUiThread(() => InsertNode(args.Node));
        _fileSystemWatchingService.NodeChanged += (_, args) =>
            ExecuteInUiThread(() => UpdateNode(args.Node));
        _fileSystemWatchingService.NodeRenamed += (_, args) =>
            ExecuteInUiThread(() => RecreateNode(args.Node, args.NewName));
        _fileSystemWatchingService.NodeDeleted += (_, args) =>
            ExecuteInUiThread(() => DeleteNode(args.Node));
        _fileSystemNodes.CollectionChanged += FileSystemNodesOnCollectionChanged;
    }

    private void FileSystemNodesOnCollectionChanged(object sender, NotifyCollectionChangedEventArgs e)
    {
        this.RaisePropertyChanged(nameof(TotalFilesCount));
        this.RaisePropertyChanged(nameof(TotalDirectoriesCount));
        this.RaisePropertyChanged(nameof(TotalFilesSize));
        UpdateBriefColumnWidth(e);
    }

    private void UpdateBriefColumnWidth(NotifyCollectionChangedEventArgs e)
    {
        if (e.Action == NotifyCollectionChangedAction.Add && e.NewItems is not null)
        {
            foreach (IFileSystemNodeViewModel node in e.NewItems)
            {
                _longestNodeNameLength = Math.Max(_longestNodeNameLength, node.FullName?.Length ?? 0);
            }
        }
        else
        {
            _longestNodeNameLength = _fileSystemNodes.Select(node => node.FullName?.Length ?? 0).DefaultIfEmpty(0).Max();
        }

        var width = CalculateBriefColumnWidth(_longestNodeNameLength);
        if (Math.Abs(width - _briefColumnWidth) > double.Epsilon)
        {
            _briefColumnWidth = width;
            this.RaisePropertyChanged(nameof(BriefColumnWidth));
        }
    }

    // Brief columns fit the longest visible name, within bounds that keep the list usable.
    public static double CalculateBriefColumnWidth(int longestNameLength) =>
        Math.Clamp(Math.Ceiling(longestNameLength / 4d) * 4 * 7.5 + 48, 160, 480);

    private void TabsListViewModelOnSelectedTabChanged(object sender, EventArgs e)
    {
        VirtualPanel = null;
        this.RaisePropertyChanged(nameof(SelectedTab));
        Activate();
    }

    private void SearchViewModelOnSearchSettingsChanged(object sender, EventArgs e) => ReloadFilesAsync().Forget();

    private async Task UpdateStateAsync()
    {
        if (!_isInitialized)
        {
            return;
        }

        var navigationVersion = Interlocked.Increment(ref _navigationVersion);
        try
        {
            await UpdateStateCoreAsync(navigationVersion);
        }
        catch (OperationCanceledException)
        {
            // Superseded navigation is expected.
        }
        catch (Exception exception)
        {
            _logger.LogError(exception, "Unable to navigate to {Directory}",
                _filePanelDirectoryObserver.CurrentDirectory);
            SetNavigationError($"Navigation failed: {exception.Message}");
            IsLoading = false;
        }
    }

    private async Task UpdateStateCoreAsync(long navigationVersion)
    {
        VirtualPanel = null;
        Activate();

        var previousCurrentDirectory = _currentDirectory;
        var newCurrentDirectory = _filePanelDirectoryObserver.CurrentDirectory;

        IsLoading = true;
        var hasAccess = await Task.Run(() => _permissionsService.CheckIfHasAccess(newCurrentDirectory));
        if (navigationVersion != Volatile.Read(ref _navigationVersion))
        {
            return;
        }
        if (!hasAccess)
        {
            IsLoading = false;
            var parameter = new AccessDeniedNavigationParameter(newCurrentDirectory);
            await _dialogService.ShowDialogAsync(nameof(AccessDeniedDialogViewModel), parameter);
            _filePanelDirectoryObserver.CurrentDirectory = previousCurrentDirectory;

            return;
        }

        this.RaiseAndSetIfChanged(ref _currentDirectory, newCurrentDirectory);
        ApplyAutomaticCustomViewMode(newCurrentDirectory);

        if (!string.Equals(previousCurrentDirectory, newCurrentDirectory, StringComparison.OrdinalIgnoreCase) &&
            _visiblePathsFilter is not null)
        {
            _visiblePathsFilter = null;
            this.RaisePropertyChanged(nameof(IsSelectedFilesView));
        }

        if (previousCurrentDirectory is not null)
        {
            _fileSystemWatchingService.StopWatching(previousCurrentDirectory);
        }

        if (!string.Equals(previousCurrentDirectory, newCurrentDirectory, StringComparison.OrdinalIgnoreCase))
        {
            ClearSelection();
        }

        await ReloadFilesAsync();
        if (navigationVersion != Volatile.Read(ref _navigationVersion))
        {
            return;
        }
        _fileSystemWatchingService.StartWatching(CurrentDirectory);
        LoadDirectoryViewModel();

        CurrentDirectoryChanged.Raise(this, EventArgs.Empty);
        this.RaisePropertyChanged(nameof(ParentDirectory));
    }

    private void ApplyAutomaticCustomViewMode(string directory)
    {
        try
        {
            var path = Path.Combine(MenuViewModel.GetRikerCommanderConfigurationDirectory(), "view-modes.txt");
            var definitions = CustomViewModeConfiguration.Load(path);
            var automatic = CustomViewModeConfiguration.FindAutomaticMode(definitions, directory);
            if (automatic is not null)
            {
                SetViewMode(PanelViewMode.Custom, automatic.Columns);
            }
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            _logger.LogWarning(exception, "Unable to apply automatic custom view mode for {Directory}", directory);
        }
    }

    private void SetNavigationError(string message)
    {
        NavigationError = message;
        this.RaisePropertyChanged(nameof(HasNavigationError));
    }

    private void UpdateNode(string nodePath) => RecreateNode(nodePath, nodePath);

    private void RecreateNode(string oldName, string newName)
    {
        var wasFocused = FocusedNode?.FullPath == oldName;
        var isSelected = CleanupSelection(oldName);
        RemoveNode(oldName);
        InsertNode(newName, isSelected);
        if (wasFocused) FocusedNode = GetViewModel(newName) ?? _fileSystemNodes.FirstOrDefault();
    }

    private void InsertNode(string nodePath, bool isSelected = false)
    {
        if (!CheckIfShouldShowNode(nodePath))
        {
            return;
        }

        var newNodeModel = _fileSystemNodeViewModelFactory.Create(nodePath);
        if (newNodeModel is null)
        {
            return;
        }

        PrepareNodeForView(newNodeModel);

        var index = GetInsertIndex(newNodeModel);
        _fileSystemNodes.Insert(index, newNodeModel);
        this.RaisePropertyChanged(nameof(DirectoryNodes));

        if (isSelected)
        {
            SelectNode(nodePath);
        }
    }

    private void DeleteNode(string nodePath)
    {
        CleanupSelection(nodePath);
        RemoveNode(nodePath);
    }

    private void RemoveNode(string nodePath)
    {
        var nodeViewModel = GetViewModel(nodePath);
        if (nodeViewModel is not null)
        {
            var index = _fileSystemNodes.IndexOf(nodeViewModel);
            _fileSystemNodes.Remove(nodeViewModel);
            if (ReferenceEquals(FocusedNode, nodeViewModel))
                FocusedNode = _fileSystemNodes.Count == 0 ? null : _fileSystemNodes[Math.Min(index, _fileSystemNodes.Count - 1)];
            this.RaisePropertyChanged(nameof(DirectoryNodes));
        }
    }

    private bool CleanupSelection(string nodePath)
    {
        var isSelected = CheckIfSelected(nodePath);
        if (isSelected)
        {
            UnselectNode(nodePath);
        }

        return isSelected;
    }

    private void SelectedNodesOnCollectionChanged(object sender, NotifyCollectionChangedEventArgs e)
    {
        if (e.OldItems is not null)
        {
            foreach (var node in e.OldItems.OfType<IFileSystemNodeViewModel>()) node.IsMarked = false;
        }
        if (e.NewItems is not null)
        {
            foreach (var node in e.NewItems.OfType<IFileSystemNodeViewModel>()) node.IsMarked = true;
        }
        if (e.Action == NotifyCollectionChangedAction.Reset)
        {
            foreach (var node in _fileSystemNodes) node.IsMarked = false;
        }
    }

    private void SelectNode(string nodePath) =>
        SelectionAdded.Raise(this, new SelectionAddedEventArgs(nodePath));

    private void UnselectNode(string nodePath) =>
        SelectionRemoved.Raise(this, new SelectionRemovedEventArgs(nodePath));

    private bool CheckIfSelected(string nodePath) =>
        _selectedFileSystemNodes.Any(node => node.FullPath == nodePath);

    private async Task ReloadFilesAsync()
    {
        var requestVersion = Interlocked.Increment(ref _reloadVersion);
        CancelPreviousSearchIfNeeded();
        _customColumnCancellationTokenSource?.Cancel();
        _customColumnCancellationTokenSource = _viewMode == PanelViewMode.Custom &&
                                               _customColumnProviders.Count > 0
            ? new CancellationTokenSource()
            : null;

        var cancellation = new CancellationTokenSource();
        _cancellationTokenSource = cancellation;
        var token = cancellation.Token;
        var isRecursive = false;
        IsLoading = true;
        SetNavigationError(null);

        try
        {
            _specification = SearchViewModel.GetSpecification();
            isRecursive = _specification.IsRecursive;
            if (isRecursive)
            {
                RecursiveSearch(_specification, cancellation, requestVersion);
                InsertParentDirectory();
                return;
            }

            var directory = CurrentDirectory;
            var specification = _specification;
            var comparer = GetComparer();
            var models = await Task.Run(() =>
            {
                // Returning instead of throwing keeps superseded reloads from breaking into the debugger.
                if (token.IsCancellationRequested)
                {
                    return null;
                }

                var directories = _directoryService.GetChildDirectories(directory, specification);
                var files = _fileService.GetFiles(directory, specification);
                if (token.IsCancellationRequested)
                {
                    return null;
                }

                return directories
                    .Select(item => _fileSystemNodeViewModelFactory.Create(item))
                    .Concat(files.Select(_fileSystemNodeViewModelFactory.Create))
                    .Where(model => model is not null)
                    .Where(model => IsPathVisible(model.FullPath) && IsProgramVisible(model.FullPath))
                    .OrderBy(model => model, comparer)
                    .ToArray();
            }, token);

            if (models is null || token.IsCancellationRequested ||
                requestVersion != Volatile.Read(ref _reloadVersion) ||
                !string.Equals(directory, CurrentDirectory, StringComparison.OrdinalIgnoreCase))
            {
                return;
            }

            ReleaseThumbnails();
            var cursorPath = FocusedNode?.FullPath;
            var markedPaths = _selectedFileSystemNodes.Select(node => node.FullPath).ToHashSet(StringComparer.Ordinal);
            FocusedNode = null;
            ClearSelection();
            _fileSystemNodes.Clear();
            _fileSystemNodes.AddRange(models.Select(PrepareNodeForView));
            InsertParentDirectory();
            foreach (var node in SelectableNodes.Where(node => markedPaths.Contains(node.FullPath)).ToArray())
                SelectNode(node.FullPath);
            FocusedNode = _fileSystemNodes.FirstOrDefault(node => node.FullPath == cursorPath)
                ?? _fileSystemNodes.FirstOrDefault(node => node is not IDirectoryViewModel {IsParentDirectory: true})
                ?? _fileSystemNodes.FirstOrDefault();
            this.RaisePropertyChanged(nameof(DirectoryNodes));
        }
        catch (OperationCanceledException)
        {
            // A newer navigation/filter/sort request superseded this one.
        }
        catch (Exception exception)
        {
            _logger.LogError(exception, "Unable to load directory {Directory}", CurrentDirectory);
            SetNavigationError($"Unable to open '{CurrentDirectory}': {exception.Message}");
        }
        finally
        {
            if (!isRecursive && requestVersion == Volatile.Read(ref _reloadVersion))
            {
                IsLoading = false;
            }
        }
    }

    private void GoToParentDirectory() => _filePanelDirectoryObserver.CurrentDirectory = ParentDirectory.FullPath;

    private void LoadDirectoryViewModel()
    {
        var directory = _directoryService.GetDirectory(CurrentDirectory);

        CurrentNode = _fileSystemNodeViewModelFactory.Create(directory);
    }

    private void CancelPreviousSearchIfNeeded() => _cancellationTokenSource?.Cancel();

    private void RecursiveSearch(ISpecification<NodeModelBase> specification,
        CancellationTokenSource cancellation, long requestVersion)
    {
        ReleaseThumbnails();
        FocusedNode = null;
        _fileSystemNodes.Clear();

        void RecursiveSearchResultOnNodeFoundEvent(object sender, NodeFoundEventArgs args) =>
            ExecuteInUiThread(() =>
            {
                // Hits from a superseded search must not leak into the newer listing.
                if (requestVersion == Volatile.Read(ref _reloadVersion))
                {
                    InsertNode(args.NodePath);
                }
            });

        var recursiveSearchResult = _recursiveSearchService.Search(CurrentDirectory, specification,
            cancellation.Token);
        recursiveSearchResult.NodeFoundEvent += RecursiveSearchResultOnNodeFoundEvent;

        recursiveSearchResult.Task.Value.ContinueWith(task =>
        {
            recursiveSearchResult.NodeFoundEvent -= RecursiveSearchResultOnNodeFoundEvent;
            ExecuteInUiThread(() =>
            {
                if (requestVersion != Volatile.Read(ref _reloadVersion))
                {
                    return;
                }

                IsLoading = false;
                if (task.IsFaulted && task.Exception is not null)
                {
                    var exception = task.Exception.GetBaseException();
                    _logger.LogError(exception, "Recursive search failed in {Directory}", CurrentDirectory);
                    SetNavigationError($"Search failed: {exception.Message}");
                }
            });
        }, TaskScheduler.Default).Forget();
    }

    private void ReleaseThumbnails()
    {
        foreach (var file in _fileSystemNodes.OfType<FileViewModel>())
        {
            file.ClearThumbnail();
        }
    }

    private IFileSystemNodeViewModel PrepareNodeForView(IFileSystemNodeViewModel node)
    {
        if (ShowCommentColumn)
        {
            LoadComment(node);
        }
        if (_viewMode == PanelViewMode.Thumbnails && node is FileViewModel file)
        {
            file.LoadThumbnail();
        }
        if (_viewMode == PanelViewMode.Custom &&
            _customColumnProviders.Count > 0 &&
            node is FileViewModel customColumnFile &&
            _customColumnCancellationTokenSource is { } customColumnCancellation)
        {
            customColumnFile.ClearCustomColumnValues();
            _ = LoadCustomColumnValuesAsync(customColumnFile, customColumnCancellation.Token);
        }

        return node;
    }

    private void InsertParentDirectory()
    {
        if (ParentDirectory is not null)
        {
            var parentDirectoryViewModel = _fileSystemNodeViewModelFactory.Create(ParentDirectory, true);

            _fileSystemNodes.Insert(0, parentDirectoryViewModel);
        }
    }

    private void SelectedFileSystemNodesOnCollectionChanged(object sender, NotifyCollectionChangedEventArgs e)
    {
        var nodesToAdd = e.NewItems?
            .Cast<IFileSystemNodeViewModel>()
            .Select(f => f.FullPath);
        if (IsActive && nodesToAdd is not null)
        {
            _nodesSelectionService.SelectNodes(nodesToAdd);
        }

        var nodesToRemove = e.OldItems?
            .Cast<IFileSystemNodeViewModel>()
            .Select(f => f.FullPath);
        if (IsActive && nodesToRemove is not null)
        {
            _nodesSelectionService.UnselectNodes(nodesToRemove);
        }
        if (IsActive && e.Action == NotifyCollectionChangedAction.Reset)
        {
            _nodesSelectionService.UnselectNodes(_nodesSelectionService.SelectedNodes);
        }

        this.RaisePropertyChanged(nameof(SelectedFilesCount));
        this.RaisePropertyChanged(nameof(SelectedFilesSize));
        this.RaisePropertyChanged(nameof(SelectedDirectoriesCount));
        this.RaisePropertyChanged(nameof(AreAnyFileSystemNodesSelected));
        this.RaisePropertyChanged(nameof(CanMultiRename));
        this.RaisePropertyChanged(nameof(CanChecksum));
        this.RaisePropertyChanged(nameof(CanViewFile));
    }

    public bool CanMultiRename => OperationNodes.Any(node =>
        node is not IDirectoryViewModel directory || !directory.IsParentDirectory);

    public bool CanChecksum => OperationNodes.OfType<IFileViewModel>().Any();

    public bool CanViewFile => OperationNodes.OfType<IFileViewModel>().Any();

    private async Task MultiRenameAsync()
    {
        var items = OperationNodes
            .Where(node => node is not IDirectoryViewModel directory || !directory.IsParentDirectory)
            .Select(node => new MultiRenameItem
            {
                FullPath = node.FullPath,
                Name = node.FullName,
                IsDirectory = node is IDirectoryViewModel,
                LastModifiedDateTime = node.LastModifiedDateTime,
                Size = node is IFileViewModel file ? file.Size : 0
            })
            .ToArray();

        if (items.Length == 0)
        {
            return;
        }

        var parameter = new MultiRenameNavigationParameter(items);
        var result = await _dialogService.ShowDialogAsync<MultiRenameDialogResult, MultiRenameNavigationParameter>(
            nameof(MultiRenameDialogViewModel), parameter);

        if (result?.Succeeded == true && result.Renamed > 0)
        {
            await ReloadFilesAsync();
        }
    }

    private Task ShowChecksumDialogAsync()
    {
        var files = OperationNodes.OfType<IFileViewModel>().Select(file => file.FullPath).ToArray();
        if (files.Length == 0)
        {
            return Task.CompletedTask;
        }

        var parameter = new ChecksumNavigationParameter(CurrentDirectory, files);
        return _dialogService.ShowDialogAsync(nameof(ChecksumDialogViewModel), parameter);
    }

    private Task ShowFileViewerAsync()
    {
        var paths = _fileSystemNodes.OfType<IFileViewModel>()
            .Select(file => file.FullPath)
            .ToArray();
        if (paths.Length == 0)
        {
            return Task.CompletedTask;
        }

        var focusedPath = FocusedNode is IFileViewModel focusedFile
            ? focusedFile.FullPath
            : OperationNodes.OfType<IFileViewModel>().FirstOrDefault()?.FullPath;
        var comparer = OperatingSystem.IsWindows() ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal;
        var index = Array.FindIndex(paths, path => comparer.Equals(path, focusedPath));
        if (index < 0)
        {
            index = 0;
            focusedPath = paths[index];
        }

        var parameter = new FileViewerNavigationParameter(focusedPath, paths, index);
        return _dialogService.ShowDialogAsync(nameof(FileViewerDialogViewModel), parameter);
    }

    private int GetInsertIndex(IFileSystemNodeViewModel newNodeViewModel)
    {
        if (SelectedTab.SortingViewModel.SortingColumn == SortingMode.None)
        {
            return _fileSystemNodes.Count;
        }

        var comparer = GetComparer();
        var index = _fileSystemNodes.BinarySearch(newNodeViewModel, comparer);

        return index < 0 ? index ^ -1 : index;
    }

    private IComparer<IFileSystemNodeViewModel> GetComparer() =>
        _comparerFactory.Create(SelectedTab.SortingViewModel);

    private IFileSystemNodeViewModel GetViewModel(string nodePath) =>
        _fileSystemNodes.FirstOrDefault(n => n.FullPath == nodePath);

    private static IFileSystemNodeViewModel LoadComment(IFileSystemNodeViewModel node)
    {
        if (node is null || string.IsNullOrWhiteSpace(node.FullPath))
        {
            return node;
        }

        try
        {
            var directory = Path.GetDirectoryName(node.FullPath);
            var descriptionPath = directory is null ? null : Path.Combine(directory, "descript.ion");
            if (descriptionPath is null || !File.Exists(descriptionPath))
            {
                node.Comment = string.Empty;
                return node;
            }

            var fileName = Path.GetFileName(node.FullPath);
            foreach (var rawLine in File.ReadLines(descriptionPath))
            {
                var line = rawLine.Trim();
                if (line.Length == 0 || line.StartsWith('#'))
                {
                    continue;
                }

                string entryName;
                string comment;
                if (line[0] == '"')
                {
                    var quote = line.IndexOf('"', 1);
                    if (quote < 0) continue;
                    entryName = line.Substring(1, quote - 1);
                    comment = line[(quote + 1)..].Trim();
                }
                else
                {
                    var separator = line.IndexOfAny(new[] {' ', '\t'});
                    if (separator < 0) continue;
                    entryName = line[..separator];
                    comment = line[(separator + 1)..].Trim();
                }

                if (string.Equals(entryName, fileName, StringComparison.OrdinalIgnoreCase))
                {
                    node.Comment = comment;
                    return node;
                }
            }
        }
        catch (IOException)
        {
            // A locked or concurrently rewritten descript.ion file must not block listing.
        }
        catch (UnauthorizedAccessException)
        {
            // Comments are optional; inaccessible metadata is shown as empty.
        }

        node.Comment = string.Empty;
        return node;
    }

    private void ExecuteInUiThread(Action action) => _applicationDispatcher.Dispatch(action);

    private bool CheckIfShouldShowNode(string nodePath) =>
        IsPathVisible(nodePath) && IsProgramVisible(nodePath) &&
        (_specification?.IsSatisfiedBy(_nodeService.GetNode(nodePath)) ?? true);

    private bool IsPathVisible(string nodePath) =>
        _visiblePathsFilter is null || _visiblePathsFilter.Contains(Path.GetFullPath(nodePath));

    private bool IsProgramVisible(string path)
    {
        if (!_showProgramsOnly || Directory.Exists(path)) return true;
        if (!File.Exists(path)) return false;

        if (OperatingSystem.IsWindows())
        {
            return new[] {".exe", ".com", ".bat", ".cmd", ".msi", ".ps1"}
                .Contains(Path.GetExtension(path), StringComparer.OrdinalIgnoreCase);
        }

        try
        {
            const UnixFileMode executableBits = UnixFileMode.UserExecute |
                                                UnixFileMode.GroupExecute |
                                                UnixFileMode.OtherExecute;
            return (File.GetUnixFileMode(path) & executableBits) != 0;
        }
        catch (IOException)
        {
            return string.Equals(Path.GetExtension(path), ".sh", StringComparison.OrdinalIgnoreCase);
        }
        catch (UnauthorizedAccessException)
        {
            return string.Equals(Path.GetExtension(path), ".sh", StringComparison.OrdinalIgnoreCase);
        }
    }
}