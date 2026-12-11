using System.Threading;
using System.Threading.Tasks;

namespace RikerCommander.Services.Abstractions.Operations;

public interface IInternalOperation : IOperationWithProgress, IStatefulOperation
{
    Task RunAsync(CancellationToken cancellationToken);
}