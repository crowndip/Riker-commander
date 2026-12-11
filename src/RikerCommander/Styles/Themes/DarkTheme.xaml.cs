using Avalonia.Markup.Xaml;
using AvaloniaStyles = Avalonia.Styling.Styles;

namespace RikerCommander.Styles.Themes;

public partial class DarkTheme : AvaloniaStyles
{
    public DarkTheme() => AvaloniaXamlLoader.Load(this);
}