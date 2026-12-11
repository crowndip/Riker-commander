using RikerCommander.Services.Abstractions.Models.Operations;
using RikerCommander.ViewModels.Services;

namespace RikerCommander.ViewModels.Implementations.Dialogs.Results;

public class OverwriteOptionsDialogResult : DialogResultBase
{
    public OperationContinuationOptions Options { get; }

    public OverwriteOptionsDialogResult(OperationContinuationOptions options)
    {
        Options = options;
    }
}