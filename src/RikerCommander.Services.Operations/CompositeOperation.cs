using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using RikerCommander.Extensions;
using RikerCommander.Services.Abstractions;
using RikerCommander.Services.Abstractions.Exceptions;
using RikerCommander.Services.Abstractions.Extensions;
using RikerCommander.Services.Abstractions.Models.Enums;
using RikerCommander.Services.Abstractions.Models.EventArgs;
using RikerCommander.Services.Abstractions.Models.Operations;
using RikerCommander.Services.Abstractions.Operations;
using RikerCommander.Services.Operations.Models;

namespace RikerCommander.Services.Operations;

public class CompositeOperation : OperationWithProgressBase, ICompositeOperation
{
    private readonly IFileNameGenerationService _fileNameGenerationService;
    private readonly IReadOnlyList<OperationGroup> _groupedOperationsToExecute;

    private readonly IDictionary<string, ISelfBlockingOperation> _blockedOperationsDictionary;
    private readonly ConcurrentQueue<(string SourceFilePath, string DestinationFilePath)> _blockedFilesQueue;
    private readonly object _locker;

    private int _finishedOperationsCount;
    private int _completedOperationsCount;
    private int _currentOperationsGroupIndex;
    private IReadOnlyList<IInternalOperation> _currentOperationsGroup;
    private int _totalOperationsCount;
    private int _operationExecutionFailed;
    private readonly CancellationTokenSource _cancellationTokenSource;
    private TaskCompletionSource<bool> _taskCompletionSource;
    private OperationContinuationMode? _continuationMode;

    public OperationInfo Info { get; }

    public (string SourceFilePath, string DestinationFilePath) CurrentBlockedFile =>
        _blockedFilesQueue.TryPeek(out var blockedFile) ? blockedFile : default;

    public event EventHandler<EventArgs> Blocked;

    public CompositeOperation(
        IFileNameGenerationService fileNameGenerationService,
        IReadOnlyList<OperationGroup> groupedOperationsToExecute,
        OperationInfo operationInfo)
    {
        _fileNameGenerationService = fileNameGenerationService;
        _groupedOperationsToExecute = groupedOperationsToExecute;

        Info = operationInfo;

        _blockedOperationsDictionary = new ConcurrentDictionary<string, ISelfBlockingOperation>();
        _blockedFilesQueue = new ConcurrentQueue<(string SourceFilePath, string DestinationFilePath)>();
        _cancellationTokenSource = new CancellationTokenSource();
        _locker = new object();
    }

    public async Task RunAsync()
    {
        var operations = _groupedOperationsToExecute.Select(g => g.Operations).ToArray();

        await ExecuteOperationsAsync(operations);
    }

    public async Task ContinueAsync(OperationContinuationOptions options)
    {
        if (options.ApplyToAll)
        {
            _continuationMode = options.Mode;
        }

        _blockedFilesQueue.TryDequeue(out _);

        var operation = _blockedOperationsDictionary[options.FilePath];
        _blockedOperationsDictionary.Remove(options.FilePath);

        await operation.ContinueAsync(options);
        await ProcessNextBlockedTaskAsync();
    }

    public async Task CancelAsync()
    {
        _cancellationTokenSource.Cancel();

        while (_blockedFilesQueue.Any())
        {
            await ProcessNextBlockedTaskAsync();
        }

        if (_taskCompletionSource is not null)
        {
            await _taskCompletionSource.Task;
        }
    }

    private async Task ExecuteOperationsAsync(
        IReadOnlyList<IReadOnlyList<IInternalOperation>> groupedOperationsToExecute)
    {
        var cancellationToken = _cancellationTokenSource.Token;

        var nonEmptyGroups = groupedOperationsToExecute
            .Where(group => group.Count > 0)
            .ToArray();
        _totalOperationsCount = nonEmptyGroups.Sum(group => group.Count);
        _currentOperationsGroupIndex = 0;
        _completedOperationsCount = 0;

        if (_totalOperationsCount == 0)
        {
            SetFinalProgress();
            return;
        }

        foreach (var operationsGroup in nonEmptyGroups)
        {
            cancellationToken.ThrowIfCancellationRequested();

            // A later group is a destructive follow-up (currently the source deletion
            // phase of a move). It must only run when every prerequisite operation
            // completed successfully. Skipped, cancelled and failed copies all leave
            // their source in place.
            if (_currentOperationsGroupIndex > 0
                && nonEmptyGroups[_currentOperationsGroupIndex - 1]
                    .Any(operation => operation.State != OperationState.Finished))
            {
                throw new OperationFailedException();
            }

            _taskCompletionSource = new TaskCompletionSource<bool>(
                TaskCreationOptions.RunContinuationsAsynchronously);

            _finishedOperationsCount = 0;
            _operationExecutionFailed = 0;
            _currentOperationsGroup = operationsGroup;

            for (var i = 0; i < operationsGroup.Count; i++)
            {
                cancellationToken.ThrowIfCancellationRequested();

                var currentOperation = operationsGroup[i];

                SubscribeToEvents(currentOperation);

                RunOperation(currentOperation, cancellationToken);
            }

            var groupExecutionResult = await _taskCompletionSource.Task;
            if (!groupExecutionResult)
            {
                throw new OperationFailedException();
            }

            _completedOperationsCount += operationsGroup.Count;
            _currentOperationsGroupIndex++;
        }

        _currentOperationsGroup = null;
        SetFinalProgress();
    }

    private void RunOperation(IInternalOperation operation, CancellationToken cancellationToken) =>
        Task
            .Run(() => operation.RunAsync(cancellationToken), cancellationToken)
            .ContinueWith(t =>
            {
                if (t.IsCanceled && operation.State == OperationState.NotStarted)
                {
                    FinishOperation(operation);
                }

                if (t.IsFaulted && !operation.State.IsCompleted())
                {
                    // Observe the exception and make sure a broken internal operation
                    // cannot leave the composite operation waiting forever.
                    _ = t.Exception;
                    Interlocked.Exchange(ref _operationExecutionFailed, 1);
                    FinishOperation(operation);
                }
            });

    private async void OperationOnStateChanged(object sender, OperationStateChangedEventArgs e)
    {
        var state = e.OperationState;

        if (state is OperationState.Blocked)
        {
            var operation = (ISelfBlockingOperation) sender;
            await ProcessBlockedTaskAsync(operation);

            return;
        }

        if (state.IsCompleted())
        {
            var operation = (IInternalOperation) sender;

            FinishOperation(operation);
        }

        UpdateProgress();
    }

    private void FinishOperation(IInternalOperation operation)
    {
        UnsubscribeFromEvents(operation);

        var finishedOperationsCount = Interlocked.Increment(ref _finishedOperationsCount);
        if (finishedOperationsCount != _currentOperationsGroup?.Count)
        {
            return;
        }

        var isSuccessful = _operationExecutionFailed == 0
                           && _currentOperationsGroup.All(o => !o.State.IsFailedOrCancelled());

        _taskCompletionSource.TrySetResult(isSuccessful);
    }

    private async Task ProcessNextBlockedTaskAsync()
    {
        string sourceFilePath;
        lock (_locker)
        {
            var isBlockedFileAvailable = _blockedFilesQueue.TryDequeue(out var currentBlockedFile);
            if (!isBlockedFileAvailable)
            {
                return;
            }

            sourceFilePath = currentBlockedFile.SourceFilePath;
        }

        var operation = _blockedOperationsDictionary[sourceFilePath];
        _blockedOperationsDictionary.Remove(sourceFilePath);

        await ProcessBlockedTaskAsync(operation);
    }

    private async Task ProcessBlockedTaskAsync(ISelfBlockingOperation operation)
    {
        if (_cancellationTokenSource.IsCancellationRequested)
        {
            FinishOperation((IInternalOperation) operation);

            return;
        }

        if (_continuationMode is null)
        {
            _blockedOperationsDictionary[operation.CurrentBlockedFile.SourceFilePath] = operation;
            _blockedFilesQueue.Enqueue(operation.CurrentBlockedFile);

            lock (_locker)
            {
                if (CurrentBlockedFile == operation.CurrentBlockedFile && _continuationMode is null)
                {
                    Blocked.Raise(this, EventArgs.Empty);
                }
            }
        }
        else
        {
            await ContinueWithDefaultOptionsAsync(operation, _continuationMode.Value);
        }
    }

    private async Task ContinueWithDefaultOptionsAsync(ISelfBlockingOperation operation,
        OperationContinuationMode continuationMode)
    {
        var (sourceFilePath, destinationFilePath) = operation.CurrentBlockedFile;
        OperationContinuationOptions options;
        if (continuationMode is OperationContinuationMode.Rename)
        {
            var newFilePath = _fileNameGenerationService.GenerateFullName(destinationFilePath);
            options = OperationContinuationOptions.CreateRenamingContinuationOptions(
                sourceFilePath,
                true,
                newFilePath
            );
        }
        else
        {
            options = OperationContinuationOptions.CreateContinuationOptions(
                sourceFilePath,
                true,
                continuationMode
            );
        }

        await operation.ContinueAsync(options);
    }

    private void SubscribeToEvents(IInternalOperation currentOperation)
    {
        currentOperation.StateChanged += OperationOnStateChanged;
        currentOperation.ProgressChanged += OperationOnProgressChanged;
    }

    private void UnsubscribeFromEvents(IInternalOperation currentOperation)
    {
        currentOperation.StateChanged -= OperationOnStateChanged;
        currentOperation.ProgressChanged -= OperationOnProgressChanged;
    }

    private void OperationOnProgressChanged(object sender, OperationProgressChangedEventArgs e) =>
        UpdateProgress();

    private void UpdateProgress()
    {
        if (_currentOperationsGroup is null)
        {
            return;
        }

        var currentOperationsProgress = _currentOperationsGroup.Sum(operation => operation.CurrentProgress);
        CurrentProgress = (_completedOperationsCount + currentOperationsProgress) / _totalOperationsCount;
    }
}