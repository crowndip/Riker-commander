using System.Windows.Input;

namespace RikerCommander.ViewModels.Interfaces.MainWindow.Operations;

public interface IOperationsViewModel
{
    ICommand OpenInDefaultEditorCommand { get; }

    ICommand OpenInAssociatedApplicationCommand { get; }

    ICommand CopyCommand { get; }

    ICommand MoveCommand { get; }

    ICommand CreateNewDirectoryCommand { get; }

    ICommand CreateNewFileCommand { get; }

    ICommand RemoveCommand { get; }

    ICommand MoveToTrashCommand { get; }
}