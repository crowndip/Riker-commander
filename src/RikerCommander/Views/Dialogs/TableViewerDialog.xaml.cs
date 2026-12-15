using System;
using System.ComponentModel;
using System.Linq;
using Avalonia.Controls;
using Avalonia.Data;
using Avalonia.Markup.Xaml;
using RikerCommander.ViewModels.Implementations.Dialogs;

namespace RikerCommander.Views.Dialogs;

public sealed partial class TableViewerDialog : DialogWindowBase, IDisposable
{
    private TableViewerDialogViewModel _viewModel;
    private string[] _columnNames = Array.Empty<string>();

    protected override bool IsSizeLocked => false;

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
        else if (args.PropertyName is nameof(TableViewerDialogViewModel.SortColumnIndex) or
                 nameof(TableViewerDialogViewModel.IsSortDescending))
        {
            UpdateSortHeaders();
        }
    }

    private async void OnSorting(object sender, DataGridColumnEventArgs args)
    {
        // Never allow the grid to sort just the formatted values on the current page.
        args.Handled = true;
        if (_viewModel is null || _viewModel.IsBusy || sender is not DataGrid grid)
        {
            return;
        }
        var index = grid.Columns.IndexOf(args.Column);
        if (index >= 0)
        {
            await _viewModel.SortAsync(index);
        }
    }

    private void UpdateSortHeaders()
    {
        var grid = this.FindControl<DataGrid>("RowsDataGrid");
        for (var index = 0; index < _columnNames.Length; index++)
        {
            grid.Columns[index].Header = _columnNames[index] + (_viewModel?.SortColumnIndex == index
                ? _viewModel.IsSortDescending ? " [DESC]" : " [ASC]"
                : string.Empty);
        }
    }

    // Columns are only known after the first page is read, so they are generated per result set
    // and bound by position (column names may repeat or contain any characters).
    private void RebuildColumns()
    {
        var grid = this.FindControl<DataGrid>("RowsDataGrid");
        var columns = _viewModel?.Columns ?? Array.Empty<string>();
        if (_columnNames.SequenceEqual(columns))
        {
            UpdateSortHeaders();
            return;
        }
        grid.Columns.Clear();
        _columnNames = columns.ToArray();
        for (var index = 0; index < columns.Count; index++)
        {
            grid.Columns.Add(new DataGridTextColumn
            {
                Header = columns[index],
                Binding = new ReflectionBinding($"[{index}]") {Mode = BindingMode.OneWay},
                SortMemberPath = $"[{index}]",
                MaxWidth = 600
            });
        }
        UpdateSortHeaders();
    }

    private void SelectInitialTab() =>
        this.FindControl<TabControl>("ViewerTabs").SelectedIndex = _viewModel?.HasRows == false ? 1 : 0;
}
