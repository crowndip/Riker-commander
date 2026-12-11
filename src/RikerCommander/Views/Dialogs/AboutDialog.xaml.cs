using Avalonia.Markup.Xaml;

namespace RikerCommander.Views.Dialogs;

public partial class AboutDialog : DialogWindowBase
{
    public AboutDialog()
    {
        global::Avalonia.Markup.Xaml.AvaloniaXamlLoader.Load(this);
    }
}