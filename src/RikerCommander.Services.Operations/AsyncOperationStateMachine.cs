using System;
using System.Threading.Tasks;
using RikerCommander.Extensions;
using RikerCommander.Services.Abstractions.Exceptions;
using RikerCommander.Services.Abstractions.Extensions;
using RikerCommander.Services.Abstractions.Models.Enums;
using RikerCommander.Services.Abstractions.Models.EventArgs;
using RikerCommander.Services.Abstractions.Models.Operations;
using RikerCommander.Services.Abstractions.Operations;
using Microsoft.Extensions.Logging;

namespace RikerCommander.Services.Operations;

public class AsyncOperationStateMachine : IOperation
{
    private readonly ICompositeOperation _compositeOperation;
    private readonly ILogger _logger;

    private OperationState _operationState;
    private readonly object _locker;

    public OperationState State
    {
        get
        {
            lock (_locker)
            {
                return _operationState;
            }
        }
        private set
        {
            lock (_locker)
            {
                if (_operationState == value)
                {
                    return;
                }

                _operationState = value;
            }

            var args = new OperationStateChangedEventArgs(value);
            StateChanged.Raise(this, args);
        }
    }

    public OperationInfo Info  => _compositeOperation.Info;

    public (string SourceFilePath, string DestinationFilePath) CurrentBlockedFile =>
        _compositeOperation.CurrentBlockedFile;

    public double CurrentProgress => _compositeOperation.CurrentProgress;

    public event EventHandler<OperationStateChangedEventArgs> StateChanged;

    public event EventHandler<OperationProgressChangedEventArgs> ProgressChanged
    {
        add => _compositeOperation.ProgressChanged += value;
        remove => _compositeOperation.ProgressChanged -= value;
    }

    public AsyncOperationStateMachine(
        ICompositeOperation compositeOperation,
        ILogger logger)
    {
        _compositeOperation = compositeOperation;
        _logger = logger;

        _locker = new object();

        SubscribeToEvents();
    }

    public Task RunAsync() =>
        ChangeStateAsync(OperationState.NotStarted, OperationState.InProgress);

    public Task ContinueAsync(OperationContinuationOptions options) =>
        ChangeStateAsync(OperationState.Blocked, OperationState.InProgress, options);

    public Task CancelAsync() => State switch
    {
        OperationState.NotStarted => ChangeStateAsync(OperationState.NotStarted, OperationState.Cancelled),
        OperationState.Finished or OperationState.Cancelled or OperationState.Failed or OperationState.Skipped =>
            Task.CompletedTask,
        _ => ChangeStateAsync(State, OperationState.Cancelling)
    };

    private async Task ChangeStateAsync(
        OperationState expectedState,
        OperationState requestedState,
        OperationContinuationOptions options = null)
    {
        var taskFactory = (State, requestedState) switch
        {
            _ when State == requestedState => GetCompletedTask,

            _ when State != expectedState =>
                throw new InvalidOperationException($"Inner state {State} is not {expectedState}"),

            (OperationState.NotStarted, OperationState.InProgress) =>
                WrapAsync(_compositeOperation.RunAsync, OperationState.InProgress, OperationState.Finished),

            (OperationState.NotStarted, OperationState.Cancelled) => GetCompletedTask,

            (_, OperationState.Cancelling) =>
                WrapAsync(_compositeOperation.CancelAsync, OperationState.Cancelling, OperationState.Cancelled),

            (_, OperationState.Failed) when State != OperationState.Cancelling => GetCompletedTask, // TODO: cleanup?

            (OperationState.Blocked, OperationState.InProgress) when options is null =>
                throw new ArgumentNullException(nameof(options)),

            (OperationState.Blocked, OperationState.InProgress) => () => _compositeOperation.ContinueAsync(options),

            (OperationState.Cancelling, OperationState.Cancelled) => GetCompletedTask,
            (OperationState.InProgress, OperationState.Finished) => GetCompletedTask,
            (OperationState.InProgress, OperationState.Blocked) => GetCompletedTask,

            _ => throw new InvalidOperationException($"{State} has no transition to {requestedState}")
        };

        State = requestedState;

        await taskFactory();
    }

    private Func<Task> WrapAsync(Func<Task> taskFactory,
        OperationState expectedState, OperationState requestedState) =>
        async () =>
        {
            try
            {
                await taskFactory();
                if (State == expectedState)
                {
                    await ChangeStateAsync(expectedState, requestedState);
                }
            }
            catch (OperationFailedException ex)
            {
                _logger.LogError(
                    $"{nameof(AsyncOperationStateMachine)} {nameof(OperationFailedException)} occurred: {ex}");

                await ChangeStateAsync(State, OperationState.Failed);
            }
            catch (Exception ex)
            {
                _logger.LogError(
                    $"{nameof(AsyncOperationStateMachine)} {nameof(Exception)} occurred: {ex}");

                if (State != OperationState.Cancelling && !State.IsCompleted())
                {
                    await ChangeStateAsync(State, OperationState.Failed);
                }
            }
        };

    private static Task GetCompletedTask() => Task.CompletedTask;

    private void SubscribeToEvents() => _compositeOperation.Blocked += CompositeOperationOnBlocked;

    private async void CompositeOperationOnBlocked(object sender, EventArgs e) =>
        await ChangeStateAsync(OperationState.InProgress, OperationState.Blocked);
}