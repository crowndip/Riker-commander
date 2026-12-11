using System.Threading.Tasks;

namespace RikerCommander.Services.Abstractions.Operations;

public interface IOperation : IOperationWithProgress, IOperationWithInfo,
    ISelfBlockingOperation, IStatefulOperation
{
    Task RunAsync();

    Task CancelAsync();
}