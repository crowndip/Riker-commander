using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using System.Windows.Input;
using RikerCommander.ViewModels.Implementations.MainWindow;
using RikerCommander.ViewModels.Interfaces.MainWindow.FilePanels.Nodes;
using RikerCommander.ViewModels.Interfaces.MainWindow.FilePanels.Tabs;
using RikerCommander.ViewModels.Interfaces.MainWindow.Operations;
using RikerCommander.ViewModels.Services.Interfaces;

namespace RikerCommander.ViewModels.Interfaces.MainWindow.FilePanels;

public interface IFilesPanelViewModel
{
    IVirtualPanelViewModel VirtualPanel { get; set; }

    bool HasVirtualPanel { get; }

    ITabsListViewModel TabsListViewModel { get; }

    ISearchViewModel SearchViewModel { get; }

    IOperationsViewModel OperationsViewModel { get; }

    IDirectorySelectorViewModel DirectorySelectorViewModel { get; }

    IDragAndDropOperationsMediator DragAndDropOperationsMediator { get; }

    IClipboardOperationsViewModel ClipboardOperationsViewModel { get; }

    IList<IFileSystemNodeViewModel> SelectedFileSystemNodes { get; }

    int SelectedFilesCount { get; }

    int SelectedDirectoriesCount { get; }

    string SelectedFilesSize { get; }

    int TotalFilesCount { get; }

    int TotalDirectoriesCount { get; }

    string TotalFilesSize { get; }

    IEnumerable<IFileSystemNodeViewModel> FileSystemNodes { get; }

    IEnumerable<IFileSystemNodeViewModel> DirectoryNodes { get; }

    IFileSystemNodeViewModel CurrentNode { get; }

    IFileSystemNodeViewModel FocusedNode { get; set; }

    bool IsActive { get; }

    string CurrentDirectory { get; set; }

    PanelViewMode ViewMode { get; }

    bool IsBriefView { get; }

    double BriefColumnWidth { get; }

    bool ShowExtensionColumn { get; }

    bool ShowSizeColumn { get; }

    bool ShowDateColumn { get; }

    bool ShowCommentColumn { get; }

    bool ShowCustomColumn1 { get; }

    bool ShowCustomColumn2 { get; }

    bool ShowCustomColumn3 { get; }

    bool ShowCustomColumn4 { get; }

    string CustomColumn1Header { get; }

    string CustomColumn2Header { get; }

    string CustomColumn3Header { get; }

    string CustomColumn4Header { get; }

    bool IsThumbnailView { get; }

    bool IsSelectedFilesView { get; }

    double PanelRowHeight { get; }

    bool IsLoading { get; }

    string NavigationError { get; }

    bool HasNavigationError { get; }

    event EventHandler<EventArgs> Activated;

    event EventHandler<EventArgs> Deactivated;

    event EventHandler<EventArgs> CurrentDirectoryChanged;

    event EventHandler<SelectionAddedEventArgs> SelectionAdded;

    event EventHandler<SelectionRemovedEventArgs> SelectionRemoved;

    ICommand ActivateCommand { get; }

    ICommand RefreshCommand { get; }

    ICommand GoToParentDirectoryCommand { get; }

    ICommand SortFilesCommand { get; }

    ICommand SelectAllCommand { get; }

    ICommand UnselectAllCommand { get; }

    ICommand InvertSelectionCommand { get; }

    ICommand SelectByExtensionCommand { get; }

    ICommand SaveSelectionCommand { get; }

    ICommand RestoreSelectionCommand { get; }

    ICommand GoToRootDirectoryCommand { get; }

    ICommand ToggleBranchViewCommand { get; }

    ICommand ShowAllFilesCommand { get; }

    ICommand ShowProgramsOnlyCommand { get; }

    ICommand ShowSelectedFilesOnlyCommand { get; }

    ICommand ReverseSortOrderCommand { get; }

    ICommand MultiRenameCommand { get; }

    ICommand ChecksumCommand { get; }

    ICommand ViewFileCommand { get; }

    bool CanMultiRename { get; }

    bool CanChecksum { get; }

    bool CanViewFile { get; }

    Task InitializeAsync();

    void Activate();

    void Deactivate();

    void SetViewMode(PanelViewMode mode, IEnumerable<string> customColumns = null);

    void SetSelectedPaths(IEnumerable<string> fullPaths);

    void InvertSelection(bool includeDirectories);

    void ShowOnlyPaths(IEnumerable<string> fullPaths);

    Task ShowOnlyPathsAsync(IEnumerable<string> fullPaths);

    Task ShowOnlyPathsAndSelectAsync(IEnumerable<string> visiblePaths, IEnumerable<string> selectedPaths);
}