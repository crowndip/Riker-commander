using Avalonia.Markup.Xaml;
using AvaloniaStyles = Avalonia.Styling.Styles;

namespace RikerCommander.Styles.Themes;

public partial class LightTheme : AvaloniaStyles
{
    public LightTheme() => AvaloniaXamlLoader.Load(this);
}