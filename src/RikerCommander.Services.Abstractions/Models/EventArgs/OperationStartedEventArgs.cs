using RikerCommander.Services.Abstractions.Operations;

namespace RikerCommander.Services.Abstractions.Models.EventArgs;

public class OperationStartedEventArgs : System.EventArgs
{
    public IOperation Operation { get; }

    public OperationStartedEventArgs(IOperation operation)
    {
        Operation = operation;
    }
}