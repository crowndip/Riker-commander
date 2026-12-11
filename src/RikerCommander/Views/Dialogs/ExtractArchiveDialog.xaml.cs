using Avalonia.Markup.Xaml;
using RikerCommander.ViewModels.Implementations.Dialogs.Results;

namespace RikerCommander.Views.Dialogs;

public sealed partial class ExtractArchiveDialog : DialogWindowBase<ExtractArchiveDialogResult>
{
    public ExtractArchiveDialog()
    {
        global::Avalonia.Markup.Xaml.AvaloniaXamlLoader.Load(this);
    }
}