using Avalonia.Markup.Xaml;
using RikerCommander.ViewModels.Implementations.Dialogs.Results;

namespace RikerCommander.Views.Dialogs;

public sealed partial class FtpRemoteBrowserDialog : DialogWindowBase<FtpRemoteBrowserDialogResult>
{
    public FtpRemoteBrowserDialog()
    {
        AvaloniaXamlLoader.Load(this);
    }
}
