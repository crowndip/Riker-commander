using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Markup.Xaml;
using Avalonia.VisualTree;
using RikerCommander.ViewModels.Implementations.MainWindow;
using RikerCommander.ViewModels.Interfaces.MainWindow.FilePanels;

namespace RikerCommander.Views.Main;

public sealed partial class SqlitePanelView : UserControl, IVirtualPanelView
{
    private SqlitePanelViewModel ViewModel => DataContext as SqlitePanelViewModel;

    public SqlitePanelView()
    {
        AvaloniaXamlLoader.Load(this);
    }

    public void FocusListing() => this.FindControl<DataGrid>("SqliteDataGrid").Focus();

    private void OnLoaded(object sender, RoutedEventArgs args) => FocusListing();

    private void OnCellPointerPressed(object sender, DataGridCellPointerPressedEventArgs args)
    {
        if (this.FindAncestorOfType<FilesPanelView>()?.DataContext is IFilesPanelViewModel owner && !owner.IsActive)
        {
            owner.Activate();
        }
    }

    private void OnDoubleTapped(object sender, RoutedEventArgs args)
    {
        if (args.Source is Control {DataContext: SqlitePanelEntry entry} && ViewModel is not null)
        {
            ViewModel.SelectedEntry = entry;
            ViewModel.OpenCommand.Execute(null);
            args.Handled = true;
        }
    }
}
