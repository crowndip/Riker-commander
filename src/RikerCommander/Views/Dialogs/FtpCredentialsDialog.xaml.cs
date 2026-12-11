using Avalonia.Controls;
using Avalonia.Markup.Xaml;
using RikerCommander.ViewModels.Implementations.Dialogs.Results;

namespace RikerCommander.Views.Dialogs;

public sealed partial class FtpCredentialsDialog : DialogWindowBase<FtpCredentialsDialogResult>
{
    public FtpCredentialsDialog()
    {
        AvaloniaXamlLoader.Load(this);
    }

    protected override void OnOpened()
    {
        var userName = this.FindControl<TextBox>("UserNameTextBox");
        userName.Focus();
        userName.SelectAll();
        base.OnOpened();
    }
}