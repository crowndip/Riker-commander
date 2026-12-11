using Avalonia.Markup.Xaml;

namespace RikerCommander.Views.Dialogs;

public partial class AccessDeniedDialog : DialogWindowBase
{
    public AccessDeniedDialog()
    {
        global::Avalonia.Markup.Xaml.AvaloniaXamlLoader.Load(this);
    }
}