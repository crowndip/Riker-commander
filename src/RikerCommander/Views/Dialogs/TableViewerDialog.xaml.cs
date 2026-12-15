using System;
using System.ComponentModel;
using Avalonia.Controls;
using Avalonia.Data;
using Avalonia.Markup.Xaml;
using RikerCommander.ViewModels.Implementations.Dialogs;

namespace RikerCommander.Views.Dialogs;

public sealed partial class TableViewerDialog : DialogWindowBase, IDisposable
{
    private TableViewerDialogViewModel _viewModel;

    public TableViewerDialog()
    {
        AvaloniaXamlLoader.Load(this);
        DataContextChanged += OnDataContextChanged;
    }

    public void Dispose()
    {
        if (_viewModel is not null)
        {
            _viewModel.PropertyChanged -= OnViewModelPropertyChanged;
        }
        (DataContext as IDisposable)?.Dispose();
    }

    private void OnDataContextChanged(object sender, EventArgs args)
    {
        if (_viewModel is not null)
        {
            _viewModel.PropertyChanged -= OnViewModelPropertyChanged;
        }
        _viewModel = DataContext as TableViewerDialogViewModel;
        if (_viewModel is not null)
        {
            _viewModel.PropertyChanged += OnViewModelPropertyChanged;
        }
        RebuildColumns();
        SelectInitialTab();
    }

    private void OnViewModelPropertyChanged(object sender, PropertyChangedEventArgs args)
    {
        if (args.PropertyName == nameof(TableViewerDialogViewModel.Columns))
        {
            RebuildColumns();
        }
        else if (args.PropertyName == nameof(TableViewerDialogViewModel.HasRows))
        {
            SelectInitialTab();
        }
    }

    // Columns are only known after the first page is read, so they are generated per result set
    // and bound by position (column names may repeat or contain any characters).
    private void RebuildColumns()
    {
        var grid = this.FindControl<DataGrid>("RowsDataGrid");
        grid.Columns.Clear();
        var columns = _viewModel?.Columns;
        if (columns is null)
        {
            return;
        }
        for (var index = 0; index < columns.Count; index++)
        {
            grid.Columns.Add(new DataGridTextColumn
            {
                Header = columns[index],
                Binding = new ReflectionBinding($"[{index}]") {Mode = BindingMode.OneWay},
                MaxWidth = 600
            });
        }
    }

    private void SelectInitialTab() =>
        this.FindControl<TabControl>("ViewerTabs").SelectedIndex = _viewModel?.HasRows == false ? 1 : 0;
}
