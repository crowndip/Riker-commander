using System.Windows.Input;

namespace RikerCommander.ViewModels.Interfaces.MainWindow.FilePanels.Nodes;

public interface IDirectoryViewModel : IFileSystemNodeViewModel
{
    bool IsParentDirectory { get; set; }

    long? CalculatedSize { get; }

    string FormattedSize { get; }

    ICommand OpenInNewTabCommand { get; }

    void SetCalculatedSize(long? size);
}