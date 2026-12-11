using Avalonia.Markup.Xaml;
using RikerCommander.ViewModels.Implementations.Dialogs.Results;

namespace RikerCommander.Views.Dialogs;

public partial class OverwriteOptionsDialog :  DialogWindowBase<OverwriteOptionsDialogResult>
{
    public OverwriteOptionsDialog()
    {
        global::Avalonia.Markup.Xaml.AvaloniaXamlLoader.Load(this);
    }
}