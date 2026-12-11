using Avalonia.Markup.Xaml;

namespace RikerCommander.Views.Dialogs;

public sealed partial class CustomViewModesDialog : DialogWindowBase<RikerCommander.ViewModels.Implementations.Dialogs.Results.CustomViewModesDialogResult>
{
    public CustomViewModesDialog()
    {
        AvaloniaXamlLoader.Load(this);
    }
}
