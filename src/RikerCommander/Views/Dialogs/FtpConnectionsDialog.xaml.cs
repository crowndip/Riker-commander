using Avalonia.Markup.Xaml;
using RikerCommander.ViewModels.Implementations.Dialogs.Results;

namespace RikerCommander.Views.Dialogs;

public sealed partial class FtpConnectionsDialog : DialogWindowBase<FtpConnectionsDialogResult>
{
    public FtpConnectionsDialog()
    {
        AvaloniaXamlLoader.Load(this);
    }
}
