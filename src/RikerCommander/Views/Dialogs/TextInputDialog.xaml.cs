using Avalonia.Controls;
using Avalonia.Markup.Xaml;
using RikerCommander.ViewModels.Implementations.Dialogs.Results;

namespace RikerCommander.Views.Dialogs;

public sealed partial class TextInputDialog : DialogWindowBase<TextInputDialogResult>
{
    public TextInputDialog()
    {
        AvaloniaXamlLoader.Load(this);
    }

    protected override void OnOpened()
    {
        var textBox = this.FindControl<TextBox>("ValueTextBox");
        textBox.Focus();
        textBox.SelectAll();
        base.OnOpened();
    }
}
