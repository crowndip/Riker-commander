using RikerCommander.ViewModels.Services;

namespace RikerCommander.ViewModels.Implementations.Dialogs.Results;

public class RenameNodeDialogResult : DialogResultBase
{
    public string NodeName { get; }

    public RenameNodeDialogResult(string nodeName)
    {
        NodeName = nodeName;
    }
}