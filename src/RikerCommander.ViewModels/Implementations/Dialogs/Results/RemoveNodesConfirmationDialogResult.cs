using RikerCommander.ViewModels.Services;

namespace RikerCommander.ViewModels.Implementations.Dialogs.Results;

public class RemoveNodesConfirmationDialogResult : DialogResultBase
{
    public bool IsConfirmed { get; }

    public RemoveNodesConfirmationDialogResult(bool isConfirmed)
    {
        IsConfirmed = isConfirmed;
    }
}