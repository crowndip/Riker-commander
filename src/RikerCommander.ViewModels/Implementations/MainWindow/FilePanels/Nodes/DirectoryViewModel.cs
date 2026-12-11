using System.Windows.Input;
using RikerCommander.Services.Abstractions;
using RikerCommander.Services.Abstractions.Behaviors;
using RikerCommander.ViewModels.Interfaces.Behaviors;
using RikerCommander.ViewModels.Interfaces.MainWindow.FilePanels;
using RikerCommander.ViewModels.Interfaces.MainWindow.FilePanels.Nodes;
using RikerCommander.ViewModels.Services.Interfaces;
using ReactiveUI.Reactive;

namespace RikerCommander.ViewModels.Implementations.MainWindow.FilePanels.Nodes;

public class DirectoryViewModel : FileSystemNodeViewModelBase, IDirectoryViewModel
{
    private readonly IFilesOperationsMediator _filesOperationsMediator;
    private readonly IFileSizeFormatter _fileSizeFormatter;
    private long? _calculatedSize;

    public bool IsParentDirectory { get; set; }

    public long? CalculatedSize => _calculatedSize;

    public string FormattedSize => _calculatedSize.HasValue
        ? _fileSizeFormatter.GetFormattedSize(_calculatedSize.Value)
        : "<DIR>";

    public ICommand OpenInNewTabCommand { get; }

    public ICommand OpenInNewTabOnOppositePanelCommand { get; }

    public DirectoryViewModel(
        IFileSystemNodeOpeningBehavior fileSystemNodeOpeningBehavior,
        IFileSystemNodePropertiesBehavior fileSystemNodePropertiesBehavior,
        IFileSystemNodeFacade fileSystemNodeFacade,
        bool shouldShowOpenSubmenu,
        IFilesOperationsMediator filesOperationsMediator,
        IFileSizeFormatter fileSizeFormatter)
        : base(
            fileSystemNodeOpeningBehavior,
            fileSystemNodePropertiesBehavior,
            fileSystemNodeFacade,
            shouldShowOpenSubmenu)
    {
        _filesOperationsMediator = filesOperationsMediator;
        _fileSizeFormatter = fileSizeFormatter;

        OpenInNewTabCommand = ReactiveCommand.Create(OpenInNewTab);
        OpenInNewTabOnOppositePanelCommand = ReactiveCommand.Create(OpenInNewTabOnOppositePanel);
    }

    public void SetCalculatedSize(long? size)
    {
        _calculatedSize = size;
        this.RaisePropertyChanged(nameof(CalculatedSize));
        this.RaisePropertyChanged(nameof(FormattedSize));
    }

    private void OpenInNewTab() => OpenTab(_filesOperationsMediator.ActiveFilesPanelViewModel);

    private void OpenInNewTabOnOppositePanel() => OpenTab(_filesOperationsMediator.InactiveFilesPanelViewModel);

    private void OpenTab(IFilesPanelViewModel panel) => panel.TabsListViewModel.CreateNewTab(FullPath);
}