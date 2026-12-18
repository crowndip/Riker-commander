using Avalonia.Markup.Xaml;

namespace RikerCommander.Views.Dialogs;

public sealed partial class KeyboardShortcutsDialog : DialogWindowBase
{
    public KeyboardShortcutsDialog() => AvaloniaXamlLoader.Load(this);
}
