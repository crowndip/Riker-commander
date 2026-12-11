using Avalonia.Markup.Xaml;

namespace RikerCommander.Views.Dialogs;

public sealed partial class PrintDialog : DialogWindowBase
{
    public PrintDialog()
    {
        AvaloniaXamlLoader.Load(this);
    }
}
