using System.Linq;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Markup.Xaml;
using RikerCommander.ViewModels.Interfaces.MainWindow.FilePanels;

namespace RikerCommander.Views.Main;

public sealed partial class VirtualPanelHost : UserControl
{
    public VirtualPanelHost()
    {
        AvaloniaXamlLoader.Load(this);
        AddHandler(KeyDownEvent, OnKeyDown, RoutingStrategies.Tunnel);
    }

    private void OnKeyDown(object sender, KeyEventArgs args)
    {
        if (DataContext is not IVirtualPanelViewModel panel)
        {
            return;
        }

        var action = panel.Actions.FirstOrDefault(candidate => candidate.Shortcut?.Matches(args) == true);
        if (action is not null)
        {
            args.Handled = true;
            if (!panel.IsLoading && action.Command.CanExecute(null))
            {
                action.Command.Execute(null);
            }
            return;
        }

        if (args.KeyModifiers == KeyModifiers.None)
        {
            var command = args.Key switch
            {
                Key.Enter => panel.OpenCommand,
                Key.Back => panel.ParentCommand,
                Key.Escape => panel.CloseCommand,
                _ => null
            };
            if (command is not null)
            {
                args.Handled = true;
                if (command.CanExecute(null))
                {
                    command.Execute(null);
                }
                return;
            }
        }

        if (args.Key == Key.Delete ||
            args.KeyModifiers == KeyModifiers.Shift && args.Key == Key.F4 ||
            args.KeyModifiers == KeyModifiers.None &&
            args.Key is Key.F3 or Key.F4 or Key.F5 or Key.F6 or Key.F7 or Key.F8 ||
            (args.KeyModifiers & (KeyModifiers.Control | KeyModifiers.Meta)) != 0 &&
            args.Key is Key.C or Key.X or Key.V or Key.M)
        {
            panel.ExplainReadOnly();
            args.Handled = true;
        }
    }
}
