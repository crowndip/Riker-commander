using System;
using System.Threading.Tasks;

namespace RikerCommander.Services.Abstractions.Operations;

public interface ICompositeOperation : IOperationWithProgress, IOperationWithInfo,
    ISelfBlockingOperation
{
    event EventHandler<EventArgs> Blocked;

    Task RunAsync();

    Task CancelAsync();
}