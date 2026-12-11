using Avalonia.Controls;
using Avalonia.Markup.Xaml;

namespace RikerCommander.Views.Dialogs.OpenWith;

public partial class ApplicationView : UserControl
{
    public ApplicationView()
    {
        global::Avalonia.Markup.Xaml.AvaloniaXamlLoader.Load(this);
    }
}