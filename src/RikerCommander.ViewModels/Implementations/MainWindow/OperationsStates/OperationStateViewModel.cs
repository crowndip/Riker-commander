using System;
using System.Linq;
using System.Windows.Input;
using RikerCommander.Services.Abstractions;
using RikerCommander.Services.Abstractions.Models.Enums;
using RikerCommander.Services.Abstractions.Models.EventArgs;
using RikerCommander.Services.Abstractions.Operations;
using RikerCommander.ViewModels.Interfaces.MainWindow.OperationsStates;
using ReactiveUI.Reactive;
using ReactiveUI.SourceGenerators;

namespace RikerCommander.ViewModels.Implementations.MainWindow.OperationsStates;

public partial class OperationStateViewModel : ViewModelBase, IOperationStateViewModel
{
    private readonly IPathService _pathService;
    private readonly IOperation _operation;
    private readonly ITransferQueueOperation _transferQueueOperation;

    public OperationType OperationType => _operation.Info.OperationType;

    [Reactive] private double _progress;

    [Reactive] private OperationState _state;

    public int SourceFilesCount => _operation.Info.Files.Count;

    public int SourceDirectoriesCount => _operation.Info.Directories.Count;

    public bool IsProcessingSingleFile => SourceFilesCount + SourceDirectoriesCount == 1;

    public string SourceFile => IsProcessingSingleFile
        ? _pathService.GetFileName(_operation.Info.Directories.FirstOrDefault() ?? _operation.Info.Files.FirstOrDefault())
        : null;

    public string SourceDirectory => _pathService.GetFileName(_operation.Info.SourceDirectory);

    public string TargetDirectory => _pathService.GetFileName(_operation.Info.TargetDirectory);

    public bool IsQueueManaged => _transferQueueOperation is not null;

    public bool IsPaused => _transferQueueOperation?.IsPaused ?? false;

    public bool IsQueued => _transferQueueOperation?.IsQueued ?? false;

    public bool CanMoveUp => _transferQueueOperation?.CanMoveUp ?? false;

    public bool CanMoveDown => _transferQueueOperation?.CanMoveDown ?? false;

    public string QueueStatus => IsPaused ? "Paused" : IsQueued ? "Queued" : "Running";

    public string PauseResumeText => IsPaused ? "Resume" : "Pause";

    public ICommand CancelCommand { get; }

    public ICommand PauseResumeCommand { get; }

    public ICommand MoveUpCommand { get; }

    public ICommand MoveDownCommand { get; }

    public OperationStateViewModel(
        IPathService pathService,
        IOperation operation)
    {
        _pathService = pathService;
        _operation = operation;
        _transferQueueOperation = operation as ITransferQueueOperation;

        CancelCommand = ReactiveCommand.CreateFromTask(_operation.CancelAsync);
        PauseResumeCommand = ReactiveCommand.CreateFromTask(TogglePauseAsync);
        MoveUpCommand = ReactiveCommand.CreateFromTask(() =>
            _transferQueueOperation?.MoveUpAsync() ?? System.Threading.Tasks.Task.CompletedTask);
        MoveDownCommand = ReactiveCommand.CreateFromTask(() =>
            _transferQueueOperation?.MoveDownAsync() ?? System.Threading.Tasks.Task.CompletedTask);

        SubscribeToEvents();
        State = operation.State;
        Progress = operation.CurrentProgress * 100;
    }

    private void SubscribeToEvents()
    {
        _operation.ProgressChanged += OperationOnProgressChanged;
        _operation.StateChanged += OperationOnStateChanged;
        if (_transferQueueOperation is not null)
        {
            _transferQueueOperation.QueueStatusChanged += TransferQueueOperationOnQueueStatusChanged;
        }
    }

    private void UnsubscribeFromEvents()
    {
        _operation.ProgressChanged -= OperationOnProgressChanged;
        _operation.StateChanged -= OperationOnStateChanged;
        if (_transferQueueOperation is not null)
        {
            _transferQueueOperation.QueueStatusChanged -= TransferQueueOperationOnQueueStatusChanged;
        }
    }

    private void OperationOnProgressChanged(object sender, OperationProgressChangedEventArgs e)
    {
        Progress = e.CurrentProgress * 100;
    }

    private void OperationOnStateChanged(object sender, OperationStateChangedEventArgs e)
    {
        State = e.OperationState;
        switch (State)
        {
            case OperationState.NotStarted:
            case OperationState.InProgress:
            case OperationState.Blocked:
            case OperationState.Cancelling:
            case OperationState.Skipped:
                break;
            case OperationState.Finished:
            case OperationState.Cancelled:
            case OperationState.Failed:
                UnsubscribeFromEvents();
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(State), State, null);
        }
    }

    private System.Threading.Tasks.Task TogglePauseAsync()
    {
        if (_transferQueueOperation is null)
        {
            return System.Threading.Tasks.Task.CompletedTask;
        }

        return _transferQueueOperation.IsPaused
            ? _transferQueueOperation.ResumeAsync()
            : _transferQueueOperation.PauseAsync();
    }

    private void TransferQueueOperationOnQueueStatusChanged(object sender, EventArgs eventArgs)
    {
        this.RaisePropertyChanged(nameof(IsPaused));
        this.RaisePropertyChanged(nameof(IsQueued));
        this.RaisePropertyChanged(nameof(CanMoveUp));
        this.RaisePropertyChanged(nameof(CanMoveDown));
        this.RaisePropertyChanged(nameof(QueueStatus));
        this.RaisePropertyChanged(nameof(PauseResumeText));
    }
}