using Avalonia.Markup.Xaml;

namespace RikerCommander.Views.Dialogs;

public sealed partial class InternalAssociationsDialog : DialogWindowBase
{
    public InternalAssociationsDialog()
    {
        AvaloniaXamlLoader.Load(this);
    }
}
