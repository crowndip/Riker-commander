using Avalonia.Markup.Xaml;

namespace RikerCommander.Views.Dialogs;

public sealed partial class ChecksumDialog : DialogWindowBase
{
    public ChecksumDialog()
    {
        global::Avalonia.Markup.Xaml.AvaloniaXamlLoader.Load(this);
    }
}
