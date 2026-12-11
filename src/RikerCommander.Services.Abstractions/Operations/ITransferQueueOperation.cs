using System;
using System.Threading.Tasks;

namespace RikerCommander.Services.Abstractions.Operations;

/// <summary>
/// A copy or move job managed by the durable background-transfer queue.
/// </summary>
public interface ITransferQueueOperation : IOperation
{
    Guid QueueId { get; }

    DateTimeOffset EnqueuedAt { get; }

    bool IsPaused { get; }

    bool IsQueued { get; }

    bool CanMoveUp { get; }

    bool CanMoveDown { get; }

    event EventHandler QueueStatusChanged;

    Task PauseAsync();

    Task ResumeAsync();

    Task MoveUpAsync();

    Task MoveDownAsync();
}
