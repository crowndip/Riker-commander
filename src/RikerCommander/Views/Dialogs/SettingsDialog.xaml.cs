using Avalonia.Markup.Xaml;

namespace RikerCommander.Views.Dialogs;

public partial class SettingsDialog : DialogWindowBase
{
    public SettingsDialog()
    {
        global::Avalonia.Markup.Xaml.AvaloniaXamlLoader.Load(this);
    }
}