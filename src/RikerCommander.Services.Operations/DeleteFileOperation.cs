using System.Threading;
using System.Threading.Tasks;
using RikerCommander.Services.Abstractions;
using RikerCommander.Services.Abstractions.Models.Enums;
using RikerCommander.Services.Abstractions.Operations;

namespace RikerCommander.Services.Operations;

public class DeleteFileOperation : StatefulOperationWithProgressBase, IInternalOperation
{
    private readonly IFileService _fileService;
    private readonly string _fileToRemove;

    public DeleteFileOperation(
        IFileService fileService,
        string fileToRemove)
    {
        _fileService = fileService;
        _fileToRemove = fileToRemove;
    }

    public Task RunAsync(CancellationToken cancellationToken)
    {
        State = OperationState.InProgress;
        var isRemoved = _fileService.Remove(_fileToRemove);
        State = isRemoved ? OperationState.Finished : OperationState.Failed;
        SetFinalProgress();

        return Task.CompletedTask;
    }
}