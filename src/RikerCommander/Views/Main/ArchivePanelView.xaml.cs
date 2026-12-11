using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Markup.Xaml;
using Avalonia.VisualTree;
using RikerCommander.ViewModels.Implementations.MainWindow;
using RikerCommander.ViewModels.Interfaces.MainWindow.FilePanels;

namespace RikerCommander.Views.Main;

public sealed partial class ArchivePanelView : UserControl
{
    private ArchivePanelViewModel ViewModel => DataContext as ArchivePanelViewModel;

    public ArchivePanelView()
    {
        AvaloniaXamlLoader.Load(this);
        AddHandler(KeyDownEvent, OnKeyDown, RoutingStrategies.Tunnel);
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

    private void OnKeyDown(object sender, KeyEventArgs args)
    {
        if (ViewModel is null)
        {
            return;
        }
        if (args.KeyModifiers != KeyModifiers.None)
        {
            if (args.Key == Key.Delete ||
                (args.KeyModifiers & (KeyModifiers.Control | KeyModifiers.Meta)) != 0 &&
                args.Key is Key.A or Key.C or Key.X or Key.V or Key.M)
            {
                ViewModel.ExplainReadOnly();
                args.Handled = true;
            }
            return;
        }
        switch (args.Key)
        {
            case Key.Enter:
                ViewModel.OpenCommand.Execute(null);
                break;
            case Key.Back:
                ViewModel.ParentCommand.Execute(null);
                break;
            case Key.Escape:
                ViewModel.CloseCommand.Execute(null);
                break;
            case Key.F5:
                ViewModel.ExtractCommand.Execute(null);
                break;
            case Key.F3:
                ViewModel.ViewCommand.Execute(null);
                break;
            case Key.F4:
            case Key.F6:
            case Key.F7:
            case Key.F8:
            case Key.Delete:
                ViewModel.ExplainReadOnly();
                break;
            default:
                return;
        }
        args.Handled = true;
    }
}
