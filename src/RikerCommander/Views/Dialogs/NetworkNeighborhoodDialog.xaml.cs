using Avalonia.Markup.Xaml;

namespace RikerCommander.Views.Dialogs;

public sealed partial class NetworkNeighborhoodDialog : DialogWindowBase
{
    public NetworkNeighborhoodDialog() => AvaloniaXamlLoader.Load(this);
}
