using System.Windows.Input;

namespace RikerCommander.ViewModels.Interfaces.MainWindow.Operations;

public interface ITopOperationsViewModel
{
    ICommand PackCommand { get; }

    ICommand ExtractCommand { get; }

    ICommand SearchCommand { get; }

    ICommand OpenTerminalCommand { get; }
}