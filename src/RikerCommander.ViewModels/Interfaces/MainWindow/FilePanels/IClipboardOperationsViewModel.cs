using System.Threading.Tasks;
using System.Windows.Input;

namespace RikerCommander.ViewModels.Interfaces.MainWindow.FilePanels;

public interface IClipboardOperationsViewModel
{
    public ICommand CopyToClipboardCommand { get; }

    public ICommand CutToClipboardCommand { get; }

    public ICommand PasteFromClipboardCommand { get; }

    Task<bool> CanPasteAsync();
}