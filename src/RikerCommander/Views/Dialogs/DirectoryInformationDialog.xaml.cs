using Avalonia.Markup.Xaml;

namespace RikerCommander.Views.Dialogs;

public partial class DirectoryInformationDialog : DialogWindowBase
{
    public DirectoryInformationDialog()
    {
        global::Avalonia.Markup.Xaml.AvaloniaXamlLoader.Load(this);
    }
}