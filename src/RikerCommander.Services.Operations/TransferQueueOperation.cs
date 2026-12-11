using System;
using System.Threading.Tasks;
using RikerCommander.Extensions;
using RikerCommander.Services.Abstractions.Extensions;
using RikerCommander.Services.Abstractions.Models.Enums;
using RikerCommander.Services.Abstractions.Models.EventArgs;
using RikerCommander.Services.Abstractions.Models.Operations;
using RikerCommander.Services.Abstractions.Operations;

namespace RikerCommander.Services.Operations;

internal sealed class TransferQueueOperation : ITransferQueueOperation
{
    private readonly object _gate = new();
    private readonly PersistentTransferQueueService _owner;
    private readonly TaskCompletionSource<bool> _completionSource =
        new(TaskCreationOptions.RunContinuationsAsynchronously);

    private IOperation _innerOperation;
    private OperationState _state = OperationState.NotStarted;
    private double _progress;
    private bool _cancelRequested;
    private bool _pauseRequested;
    private bool _isPaused;
    private bool _isQueued = true;
    private bool _isRunning;

    public Guid QueueId => Entry.Id;

    public DateTimeOffset EnqueuedAt => Entry.EnqueuedAt;

    public OperationInfo Info { get; }

    public TransferQueueEntry Entry { get; }

    public OperationState State
    {
        get
        {
            lock (_gate)
            {
                return _state;
            }
        }
    }

    public double CurrentProgress
    {
        get
        {
            lock (_gate)
            {
                return _progress;
            }
        }
    }

    public bool IsPaused
    {
        get
        {
            lock (_gate)
            {
                return _isPaused;
            }
        }
    }

    public bool IsQueued
    {
        get
        {
            lock (_gate)
            {
                return _isQueued;
            }
        }
    }

    public bool CanMoveUp => _owner.CanMove(this, -1);

    public bool CanMoveDown => _owner.CanMove(this, 1);

    public (string SourceFilePath, string DestinationFilePath) CurrentBlockedFile =>
        _innerOperation?.CurrentBlockedFile ?? default;

    public Task<bool> Completion => _completionSource.Task;

    public event EventHandler<OperationStateChangedEventArgs> StateChanged;

    public event EventHandler<OperationProgressChangedEventArgs> ProgressChanged;

    public event EventHandler QueueStatusChanged;

    public TransferQueueOperation(
        PersistentTransferQueueService owner,
        TransferQueueEntry entry,
        bool restored)
    {
        _owner = owner;
        Entry = entry;
        _isPaused = restored || entry.IsPaused;
        Entry.IsPaused = _isPaused;
        Info = new OperationInfo(entry.OperationType, entry.ToSettings());
    }

    public Task RunAsync()
    {
        _owner.SignalWork();
        return Completion;
    }

    public async Task CancelAsync()
    {
        IOperation inner;
        lock (_gate)
        {
            if (_state.IsCompleted())
            {
                return;
            }

            _cancelRequested = true;
            _pauseRequested = false;
            _isPaused = false;
            Entry.IsPaused = false;
            inner = _innerOperation;
        }

        RaiseQueueStatusChanged();
        if (inner is null)
        {
            _owner.CancelQueued(this);
            return;
        }

        SetState(OperationState.Cancelling);
        await inner.CancelAsync();
    }

    public async Task PauseAsync()
    {
        IOperation inner;
        lock (_gate)
        {
            if (_state.IsCompleted() || _isPaused)
            {
                return;
            }

            _isPaused = true;
            Entry.IsPaused = true;
            _pauseRequested = _isRunning;
            inner = _innerOperation;
        }

        _owner.QueueChanged(this);
        RaiseQueueStatusChanged();

        // Active copies are transactionally cancelled at the current file. The queue
        // keeps the descriptor and rebuilds only the unfinished portion on resume.
        if (inner is not null)
        {
            await inner.CancelAsync();
        }
    }

    public Task ResumeAsync()
    {
        lock (_gate)
        {
            if (_state.IsCompleted() || !_isPaused)
            {
                return Task.CompletedTask;
            }

            _isPaused = false;
            Entry.IsPaused = false;
            _pauseRequested = false;
        }

        _owner.QueueChanged(this);
        RaiseQueueStatusChanged();
        _owner.SignalWork();
        return Task.CompletedTask;
    }

    public Task MoveUpAsync()
    {
        _owner.Move(this, -1);
        return Task.CompletedTask;
    }

    public Task MoveDownAsync()
    {
        _owner.Move(this, 1);
        return Task.CompletedTask;
    }

    public Task ContinueAsync(OperationContinuationOptions options) =>
        _innerOperation?.ContinueAsync(options) ?? Task.CompletedTask;

    internal async Task<bool> RunAttemptAsync(IOperation innerOperation)
    {
        lock (_gate)
        {
            if (_cancelRequested || _isPaused || _state.IsCompleted())
            {
                return false;
            }

            _innerOperation = innerOperation;
            _isQueued = false;
            _isRunning = true;
            _pauseRequested = false;
        }

        Subscribe(innerOperation);
        RaiseQueueStatusChanged();

        try
        {
            await innerOperation.RunAsync();
        }
        finally
        {
            Unsubscribe(innerOperation);
        }

        bool pauseRequested;
        bool cancelRequested;
        lock (_gate)
        {
            pauseRequested = _pauseRequested;
            cancelRequested = _cancelRequested;
            _innerOperation = null;
            _isRunning = false;
        }

        if (pauseRequested && !cancelRequested && innerOperation.State != OperationState.Finished)
        {
            lock (_gate)
            {
                _isQueued = true;
                _progress = 0;
            }
            SetState(OperationState.NotStarted);
            RaiseQueueStatusChanged();
            return false;
        }

        if (cancelRequested)
        {
            Complete(OperationState.Cancelled, false);
            return true;
        }

        var finalState = innerOperation.State;
        Complete(finalState, finalState == OperationState.Finished);
        return true;
    }

    internal void CompleteWithoutRunning(bool succeeded)
    {
        lock (_gate)
        {
            _isQueued = false;
            _isRunning = false;
        }
        SetProgress(1);
        Complete(succeeded ? OperationState.Finished : OperationState.Failed, succeeded);
    }

    internal void CancelWhileQueued()
    {
        lock (_gate)
        {
            _isQueued = false;
            _isRunning = false;
        }
        Complete(OperationState.Cancelled, false);
    }

    internal void NotifyOrderChanged() => RaiseQueueStatusChanged();

    private void Complete(OperationState state, bool succeeded)
    {
        SetState(state);
        RaiseQueueStatusChanged();
        _completionSource.TrySetResult(succeeded);
    }

    private void Subscribe(IOperation operation)
    {
        operation.ProgressChanged += InnerOnProgressChanged;
        operation.StateChanged += InnerOnStateChanged;
    }

    private void Unsubscribe(IOperation operation)
    {
        operation.ProgressChanged -= InnerOnProgressChanged;
        operation.StateChanged -= InnerOnStateChanged;
    }

    private void InnerOnProgressChanged(object sender, OperationProgressChangedEventArgs e) =>
        SetProgress(e.CurrentProgress);

    private void InnerOnStateChanged(object sender, OperationStateChangedEventArgs e)
    {
        lock (_gate)
        {
            if (_pauseRequested && e.OperationState is OperationState.Cancelling or OperationState.Cancelled)
            {
                return;
            }
        }

        SetState(e.OperationState);
    }

    private void SetProgress(double progress)
    {
        lock (_gate)
        {
            _progress = progress;
        }
        ProgressChanged.Raise(this, new OperationProgressChangedEventArgs(progress));
    }

    private void SetState(OperationState state)
    {
        lock (_gate)
        {
            if (_state == state)
            {
                return;
            }
            _state = state;
        }
        StateChanged.Raise(this, new OperationStateChangedEventArgs(state));
    }

    private void RaiseQueueStatusChanged() => QueueStatusChanged?.Invoke(this, EventArgs.Empty);
}
