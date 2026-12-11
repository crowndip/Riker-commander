using Avalonia.Controls;
using Avalonia.Markup.Xaml;

namespace RikerCommander.Views.Main;

public sealed partial class QuickViewPanelView : UserControl
{
    public QuickViewPanelView()
    {
        AvaloniaXamlLoader.Load(this);
    }
}
