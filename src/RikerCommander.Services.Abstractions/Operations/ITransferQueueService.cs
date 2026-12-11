using System.Threading.Tasks;
using RikerCommander.Services.Abstractions.Models.Enums;
using RikerCommander.Services.Abstractions.Models.Operations;

namespace RikerCommander.Services.Abstractions.Operations;

/// <summary>
/// Serial, restart-persistent queue for copy and move transfers.
/// </summary>
public interface ITransferQueueService
{
    Task<bool> EnqueueAsync(
        OperationType operationType,
        BinaryFileSystemOperationSettings settings);
}
