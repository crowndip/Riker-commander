using Avalonia.Controls;
using Avalonia.Markup.Xaml;
using RikerCommander.ViewModels.Implementations.Dialogs.Results;

namespace RikerCommander.Views.Dialogs;

public sealed partial class FileTransferDialog : DialogWindowBase<FileTransferDialogResult>
{
    public FileTransferDialog()
    {
        AvaloniaXamlLoader.Load(this);
    }

    protected override void OnOpened()
    {
        var textBox = this.FindControl<TextBox>("DestinationDirectoryTextBox");
        textBox.Focus();
        textBox.SelectAll();
        base.OnOpened();
    }
}
