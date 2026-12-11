using Avalonia.Markup.Xaml;
using RikerCommander.ViewModels.Implementations.Dialogs.Results;

namespace RikerCommander.Views.Dialogs;

public partial class RemoveNodesConfirmationDialog : DialogWindowBase<RemoveNodesConfirmationDialogResult>
{
    public RemoveNodesConfirmationDialog()
    {
        global::Avalonia.Markup.Xaml.AvaloniaXamlLoader.Load(this);
    }
}