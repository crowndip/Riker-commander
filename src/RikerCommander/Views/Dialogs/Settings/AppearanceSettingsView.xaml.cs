using Avalonia.Controls;
using Avalonia.Markup.Xaml;

namespace RikerCommander.Views.Dialogs.Settings;

public partial class AppearanceSettingsView : UserControl
{
    public AppearanceSettingsView()
    {
        global::Avalonia.Markup.Xaml.AvaloniaXamlLoader.Load(this);
    }
}