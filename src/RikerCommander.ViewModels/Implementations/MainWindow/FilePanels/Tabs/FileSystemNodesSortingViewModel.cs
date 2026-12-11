using System;
using RikerCommander.Extensions;
using RikerCommander.Services.Abstractions.Models.Enums;
using RikerCommander.ViewModels.Interfaces.MainWindow.FilePanels.Tabs;
using ReactiveUI.Binding.Reactive;
using ReactiveUI.Reactive;
using ReactiveUI.SourceGenerators;

namespace RikerCommander.ViewModels.Implementations.MainWindow.FilePanels.Tabs;

public partial class FileSystemNodesSortingViewModel : ViewModelBase, IFileSystemNodesSortingViewModel
{
    [Reactive] private SortingMode _sortingColumn;

    [Reactive(SetModifier = AccessModifier.Private)] private bool _isSortingByAscendingEnabled;

    public event EventHandler<EventArgs> SortingSettingsChanged;

    public FileSystemNodesSortingViewModel(
        SortingMode sortingColumn,
        bool isSortingByAscendingEnabled)
    {
        SortingColumn = sortingColumn;
        IsSortingByAscendingEnabled = isSortingByAscendingEnabled;

        this.WhenAnyValue(vm => vm.SortingColumn, vm => vm.IsSortingByAscendingEnabled)
            .Subscribe(_ => FireSortingSettingsChangedEvent());
    }

    public void ToggleSortingDirection() => IsSortingByAscendingEnabled = !IsSortingByAscendingEnabled;

    private void FireSortingSettingsChangedEvent() => SortingSettingsChanged.Raise(this, EventArgs.Empty);
}