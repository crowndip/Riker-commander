using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Markup.Xaml;
using Avalonia.VisualTree;
using RikerCommander.ViewModels.Implementations.MainWindow;
using RikerCommander.ViewModels.Interfaces.MainWindow.FilePanels;

namespace RikerCommander.Views.Main;

public sealed partial class ArchivePanelView : UserControl, IVirtualPanelView
{
    private ArchivePanelViewModel ViewModel => DataContext as ArchivePanelViewModel;

    public ArchivePanelView()
    {
        AvaloniaXamlLoader.Load(this);
    }

    public void FocusListing() => this.FindControl<DataGrid>("ArchiveDataGrid").Focus();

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
        if (args.Source is Control {DataContext: ArchivePanelEntry entry} && ViewModel is not null)
        {
            ViewModel.SelectedEntry = entry;
            ViewModel.OpenCommand.Execute(null);
            args.Handled = true;
        }
    }

}
