using Avalonia.Markup.Xaml;

namespace RikerCommander.Views.Dialogs;

public sealed partial class ContentCompareDialog : DialogWindowBase
{
    public ContentCompareDialog()
    {
        AvaloniaXamlLoader.Load(this);
    }
}
