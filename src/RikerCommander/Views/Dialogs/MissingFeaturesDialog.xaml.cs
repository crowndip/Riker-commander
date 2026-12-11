using Avalonia.Markup.Xaml;

namespace RikerCommander.Views.Dialogs;

public sealed partial class MissingFeaturesDialog : DialogWindowBase
{
    public MissingFeaturesDialog() => AvaloniaXamlLoader.Load(this);
}
