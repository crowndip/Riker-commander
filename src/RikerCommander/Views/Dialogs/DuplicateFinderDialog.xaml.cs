using Avalonia.Markup.Xaml;

namespace RikerCommander.Views.Dialogs;

public sealed partial class DuplicateFinderDialog : DialogWindowBase
{
    public DuplicateFinderDialog()
    {
        global::Avalonia.Markup.Xaml.AvaloniaXamlLoader.Load(this);
    }
}
