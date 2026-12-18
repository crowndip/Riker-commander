using Avalonia.Markup.Xaml;

namespace RikerCommander.Views.Dialogs;

public sealed partial class DirectoryHotlistDialog : DialogWindowBase
{
    public DirectoryHotlistDialog() => AvaloniaXamlLoader.Load(this);
}
