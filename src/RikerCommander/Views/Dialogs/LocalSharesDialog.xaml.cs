using Avalonia.Markup.Xaml;

namespace RikerCommander.Views.Dialogs;

public sealed partial class LocalSharesDialog : DialogWindowBase
{
    public LocalSharesDialog() => AvaloniaXamlLoader.Load(this);
}
