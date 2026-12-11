using System.Threading;
using System.Threading.Tasks;
using RikerCommander.Services.Abstractions;
using RikerCommander.Services.Abstractions.Models.Enums;
using RikerCommander.Services.Abstractions.Operations;

namespace RikerCommander.Services.Operations;

public class DeleteDirectoryOperation : StatefulOperationWithProgressBase, IInternalOperation
{
    private readonly IDirectoryService _directoryService;
    private readonly string _directoryToRemove;

    public DeleteDirectoryOperation(
        IDirectoryService directoryService,
        string directoryToRemove)
    {
        _directoryService = directoryService;
        _directoryToRemove = directoryToRemove;
    }

    public Task RunAsync(CancellationToken cancellationToken)
    {
        State = OperationState.InProgress;
        var isRemoved = _directoryService.RemoveRecursively(_directoryToRemove);
        State = isRemoved ? OperationState.Finished : OperationState.Failed;
        SetFinalProgress();

        return Task.CompletedTask;
    }
}