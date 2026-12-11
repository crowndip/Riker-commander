using Avalonia.Markup.Xaml;

namespace RikerCommander.Views.Dialogs;

public partial class FileInformationDialog : DialogWindowBase
{
    public FileInformationDialog()
    {
        global::Avalonia.Markup.Xaml.AvaloniaXamlLoader.Load(this);
    }
}