using Avalonia.Markup.Xaml;

namespace RikerCommander.Views.Dialogs;

public sealed partial class DirectorySynchronizationDialog : DialogWindowBase
{
    public DirectorySynchronizationDialog()
    {
        AvaloniaXamlLoader.Load(this);
    }
}
