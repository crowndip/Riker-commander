using Avalonia.Markup.Xaml;

namespace RikerCommander.Views.Dialogs;

public sealed partial class NetworkConnectionsDialog : DialogWindowBase
{
    public NetworkConnectionsDialog()
    {
        AvaloniaXamlLoader.Load(this);
    }
}
