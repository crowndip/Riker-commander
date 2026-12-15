using System.Collections.Generic;
using System.ComponentModel;
using System.Threading.Tasks;
using System.Windows.Input;

namespace RikerCommander.ViewModels.Interfaces.MainWindow.FilePanels;

/// <summary>
/// A read-only pane that replaces the regular file listing and browses a file as if it were a folder
/// (for example an archive or a database).
/// </summary>
public interface IVirtualPanelViewModel : INotifyPropertyChanged
{
    string DisplayPath { get; }
    string StatusMessage { get; }
    bool IsLoading { get; }
    IReadOnlyList<VirtualPanelAction> Actions { get; }

    ICommand OpenCommand { get; }
    ICommand ParentCommand { get; }
    ICommand CloseCommand { get; }

    Task LoadAsync();
    void Cancel();
    void ExplainReadOnly();
}
