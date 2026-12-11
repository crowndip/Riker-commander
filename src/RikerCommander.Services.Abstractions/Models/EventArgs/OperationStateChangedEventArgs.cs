using RikerCommander.Services.Abstractions.Models.Enums;

namespace RikerCommander.Services.Abstractions.Models.EventArgs;

public class OperationStateChangedEventArgs : System.EventArgs
{
    public OperationState OperationState { get; }

    public OperationStateChangedEventArgs(OperationState operationState)
    {
        OperationState = operationState;
    }
}