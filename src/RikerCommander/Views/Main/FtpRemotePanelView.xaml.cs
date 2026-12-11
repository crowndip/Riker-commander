using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Markup.Xaml;
using RikerCommander.ViewModels.Implementations.MainWindow;

namespace RikerCommander.Views.Main;

public sealed partial class FtpRemotePanelView : UserControl
{
    private FtpRemotePanelViewModel ViewModel => DataContext as FtpRemotePanelViewModel;

    public FtpRemotePanelView()
    {
        AvaloniaXamlLoader.Load(this);
    }

    private void OnPanelPointerPressed(object sender, PointerPressedEventArgs eventArgs) =>
        ViewModel?.ActivateCommand.Execute(null);

    private void OnDataGridDoubleTapped(object sender, RoutedEventArgs eventArgs)
    {
        if (ViewModel?.SelectedEntry is not null)
        {
            ViewModel.OpenCommand.Execute(null);
            eventArgs.Handled = true;
        }
    }
}
