using System.Windows.Input;
using Avalonia.Input;

namespace RikerCommander.ViewModels.Interfaces.MainWindow.FilePanels;

public sealed record VirtualPanelAction(string Label, ICommand Command, KeyGesture Shortcut = null)
{
    public string DisplayLabel => Shortcut is null ? Label : $"{Label} [{Shortcut}]";
}
