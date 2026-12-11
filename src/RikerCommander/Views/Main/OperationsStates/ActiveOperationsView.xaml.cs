using Avalonia.Controls;
using Avalonia.Markup.Xaml;

namespace RikerCommander.Views.Main.OperationsStates;

public partial class ActiveOperationsView :  UserControl
{
    public ActiveOperationsView()
    {
        global::Avalonia.Markup.Xaml.AvaloniaXamlLoader.Load(this);
    }
}