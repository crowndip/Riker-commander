using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Input;
using RikerCommander.Services.Abstractions;
using RikerCommander.Services.Abstractions.Operations;
using RikerCommander.ViewModels.Implementations.Dialogs;
using RikerCommander.ViewModels.Implementations.Dialogs.NavigationParameters;
using RikerCommander.ViewModels.Implementations.Dialogs.Results;
using RikerCommander.ViewModels.Implementations.MainWindow;
using RikerCommander.ViewModels.Interfaces.MainWindow.FilePanels.Nodes;
using RikerCommander.ViewModels.Interfaces.MainWindow.Operations;
using RikerCommander.ViewModels.Services.Implementations;
using RikerCommander.ViewModels.Services.Interfaces;
using ReactiveUI.Reactive;

namespace RikerCommander.ViewModels.Implementations.MainWindow.Operations;

public class OperationsViewModel : ViewModelBase, IOperationsViewModel
{
    private readonly IFilesOperationsMediator _filesOperationsMediator;
    private readonly IOperationsService _operationsService;
    private readonly INodesSelectionService _nodesSelectionService;
    private readonly IDialogService _dialogService;
    private readonly IDirectoryService _directoryService;
    private readonly ITrashCanService _trashCanService;
    private readonly ITextEditorService _textEditorService;

    public ICommand OpenInDefaultEditorCommand { get; }

    public ICommand OpenInAssociatedApplicationCommand { get; }

    public ICommand CopyCommand { get; }

    public ICommand MoveCommand { get; }

    public ICommand CreateNewDirectoryCommand { get; }

    public ICommand CreateNewFileCommand { get; }

    public ICommand RemoveCommand { get; }

    public ICommand MoveToTrashCommand { get; }

    public OperationsViewModel(
        IFilesOperationsMediator filesOperationsMediator,
        IOperationsService operationsService,
        INodesSelectionService nodesSelectionService,
        IDialogService dialogService,
        IDirectoryService directoryService,
        ITrashCanService trashCanService,
        ITextEditorService textEditorService)
    {
        _filesOperationsMediator = filesOperationsMediator;
        _operationsService = operationsService;
        _nodesSelectionService = nodesSelectionService;
        _dialogService = dialogService;
        _directoryService = directoryService;
        _trashCanService = trashCanService;
        _textEditorService = textEditorService;

        OpenInDefaultEditorCommand = ReactiveCommand.Create(OpenInDefaultEditor);
        OpenInAssociatedApplicationCommand = ReactiveCommand.Create(OpenInAssociatedApplication);
        CopyCommand = ReactiveCommand.CreateFromTask(CopyAsync);
        MoveCommand = ReactiveCommand.CreateFromTask(MoveAsync);
        CreateNewDirectoryCommand = ReactiveCommand.CreateFromTask(CreateNewDirectoryAsync);
        CreateNewFileCommand = ReactiveCommand.CreateFromTask(CreateNewFileAsync);
        RemoveCommand = ReactiveCommand.CreateFromTask(RemoveAsync);
        MoveToTrashCommand = ReactiveCommand.CreateFromTask(MoveToTrashAsync);
    }

    private void OpenInDefaultEditor()
    {
        EnsureLocalPanels();
        _textEditorService.OpenFiles(GetSelectedNodes());
    }

    private void OpenInAssociatedApplication()
    {
        EnsureLocalPanels();
        _textEditorService.OpenAssociatedFiles(GetSelectedNodes());
    }

    private async Task CopyAsync()
    {
        if (TryDispatchRemoteCommand(remote => remote.DownloadCommand, includeTarget: true))
        {
            return;
        }
        EnsureLocalPanels(includeTarget: true);
        await FileTransferWorkflow.RunAsync(GetSelectedNodes(), false,
            _filesOperationsMediator, _dialogService, _operationsService);
    }

    private async Task MoveAsync()
    {
        EnsureLocalPanels(includeTarget: true);
        await FileTransferWorkflow.RunAsync(GetSelectedNodes(), true,
            _filesOperationsMediator, _dialogService, _operationsService);
    }

    private async Task CreateNewDirectoryAsync()
    {
        if (TryDispatchRemoteCommand(remote => remote.CreateDirectoryCommand))
        {
            return;
        }
        EnsureLocalPanels();
        var parameter = new CreateNodeNavigationParameter(_directoryService.SelectedDirectory);
        var result = await _dialogService.ShowDialogAsync<CreateDirectoryDialogResult, CreateNodeNavigationParameter>(
            nameof(CreateDirectoryDialogViewModel), parameter);
        if (!string.IsNullOrEmpty(result?.DirectoryName))
        {
            EnsureLocalPanels();
            _operationsService.CreateDirectory(_directoryService.SelectedDirectory, result.DirectoryName);
        }
    }

    private async Task CreateNewFileAsync()
    {
        EnsureLocalPanels();
        var parameter = new CreateNodeNavigationParameter(_directoryService.SelectedDirectory);
        var result = await _dialogService.ShowDialogAsync<CreateFileDialogResult, CreateNodeNavigationParameter>(
            nameof(CreateFileDialogViewModel), parameter);
        if (!string.IsNullOrEmpty(result?.FileName))
        {
            EnsureLocalPanels();
            _operationsService.CreateFile(_directoryService.SelectedDirectory, result.FileName);
        }
    }

    private async Task RemoveAsync()
    {
        if (TryDispatchRemoteCommand(remote => remote.DeleteCommand))
        {
            return;
        }
        EnsureLocalPanels();
        var nodesToRemove = GetSelectedNodes();
        if (!nodesToRemove.Any())
        {
            return;
        }

        var navigationParameter = new NodesRemovingNavigationParameter(nodesToRemove, false);
        var result = await ShowRemoveConfirmationDialogAsync(navigationParameter);
        if (result)
        {
            EnsureLocalPanels();
            await _operationsService.RemoveAsync(nodesToRemove);
        }
    }

    private async Task MoveToTrashAsync()
    {
        if (TryDispatchRemoteCommand(remote => remote.DeleteCommand))
        {
            return;
        }
        EnsureLocalPanels();
        var nodesToRemove = GetSelectedNodes();
        if (!nodesToRemove.Any())
        {
            return;
        }

        var navigationParameter = new NodesRemovingNavigationParameter(nodesToRemove);
        var result = await ShowRemoveConfirmationDialogAsync(navigationParameter);
        if (result)
        {
            EnsureLocalPanels();
            await _trashCanService.MoveToTrashAsync(nodesToRemove);
        }
    }

    private async Task<bool> ShowRemoveConfirmationDialogAsync(
        NodesRemovingNavigationParameter navigationParameter)
    {
        var result = await _dialogService
            .ShowDialogAsync<RemoveNodesConfirmationDialogResult, NodesRemovingNavigationParameter>(
                nameof(RemoveNodesConfirmationDialogViewModel), navigationParameter);

        return result?.IsConfirmed ?? false;
    }

    private bool TryDispatchRemoteCommand(Func<FtpRemotePanelViewModel, ICommand> selectCommand,
        bool includeTarget = false)
    {
        var active = _filesOperationsMediator.ActiveFilesPanelViewModel;
        var remote = _filesOperationsMediator.RemotePanelViewModel;
        if (active is null || remote is null ||
            !ReferenceEquals(_filesOperationsMediator.RemotePanelOwner, active))
        {
            return false;
        }
        if (includeTarget)
        {
            EnsureLocalTarget();
        }
        var command = selectCommand(remote);
        if (command.CanExecute(null))
        {
            command.Execute(null);
        }
        return true;
    }

    private void EnsureLocalPanels(bool includeTarget = false)
    {
        var active = _filesOperationsMediator.ActiveFilesPanelViewModel;
        var remoteOwner = _filesOperationsMediator.RemotePanelOwner;
        if (active?.HasVirtualPanel == true || active is not null && ReferenceEquals(remoteOwner, active))
        {
            throw new InvalidOperationException("This local file operation cannot run in an archive or remote pane.");
        }
        if (includeTarget)
        {
            EnsureLocalTarget();
        }
    }

    private void EnsureLocalTarget()
    {
        var inactive = _filesOperationsMediator.InactiveFilesPanelViewModel;
        if (inactive?.HasVirtualPanel == true || inactive is not null &&
            ReferenceEquals(_filesOperationsMediator.RemotePanelOwner, inactive))
        {
            throw new InvalidOperationException("This local file operation cannot target an archive or remote pane.");
        }
    }

    private IReadOnlyList<string> GetSelectedNodes()
    {
        var selected = _nodesSelectionService.SelectedNodes.ToArray();
        if (selected.Length > 0)
        {
            return selected;
        }
        var focused = _filesOperationsMediator.ActiveFilesPanelViewModel?.FocusedNode;
        return focused is not null && focused is not IDirectoryViewModel {IsParentDirectory: true}
            ? new[] {focused.FullPath}
            : Array.Empty<string>();
    }

}