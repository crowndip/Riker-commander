using Avalonia.Markup.Xaml;
using RikerCommander.ViewModels.Implementations.Dialogs.Results;

namespace RikerCommander.Views.Dialogs;

public sealed partial class CompareDirectoriesDialog : DialogWindowBase<CompareDirectoriesDialogResult>
{
    public CompareDirectoriesDialog()
    {
        AvaloniaXamlLoader.Load(this);
    }
}
