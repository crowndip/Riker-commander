using Avalonia.Controls;
using Avalonia.Markup.Xaml;
using RikerCommander.ViewModels.Implementations.Dialogs.Results;

namespace RikerCommander.Views.Dialogs;

public partial class CreateDirectoryDialog : DialogWindowBase<CreateDirectoryDialogResult>
{
    public CreateDirectoryDialog()
    {
        global::Avalonia.Markup.Xaml.AvaloniaXamlLoader.Load(this);
    }

    protected override void OnOpened()
    {
        var textBox = this.FindControl<TextBox>("NodeNameTextBox");
        textBox.Focus();

        base.OnOpened();
    }
}