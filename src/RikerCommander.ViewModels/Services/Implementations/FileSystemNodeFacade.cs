using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using RikerCommander.ViewModels.Interfaces.MainWindow.FilePanels;
using Microsoft.Extensions.Logging;
using RikerCommander.ViewModels.Implementations.MainWindow;
using RikerCommander.Services.Abstractions;
using RikerCommander.Services.Abstractions.Archive;
using RikerCommander.Services.Abstractions.Behaviors;
using RikerCommander.Services.Abstractions.Operations;
using RikerCommander.ViewModels.Implementations.Dialogs;
using RikerCommander.ViewModels.Implementations.Dialogs.NavigationParameters;
using RikerCommander.ViewModels.Implementations.Dialogs.Results;
using RikerCommander.ViewModels.Implementations.MainWindow.FilePanels.Enums;
using RikerCommander.ViewModels.Services.Interfaces;

namespace RikerCommander.ViewModels.Services.Implementations;

public class FileSystemNodeFacade : IFileSystemNodeFacade
{
    private readonly IOperationsService _operationsService;
    private readonly IClipboardOperationsService _clipboardOperationsService;
    private readonly IFilesOperationsMediator _filesOperationsMediator;
    private readonly IDialogService _dialogService;
    private readonly ITrashCanService _trashCanService;
    private readonly IArchiveService _archiveService;
    private readonly ISystemDialogService _systemDialogService;
    private readonly IOpenWithApplicationService _openWithApplicationService;
    private readonly IPathService _pathService;
    private readonly ILogger _logger;
    private readonly IEnumerable<IVirtualPanelProvider> _virtualPanelProviders;

    public FileSystemNodeFacade(
        IOperationsService operationsService,
        IClipboardOperationsService clipboardOperationsService,
        IFilesOperationsMediator filesOperationsMediator,
        IDialogService dialogService,
        ITrashCanService trashCanService,
        IArchiveService archiveService,
        ISystemDialogService systemDialogService,
        IOpenWithApplicationService openWithApplicationService,
        IPathService pathService,
        ILogger logger,
        IEnumerable<IVirtualPanelProvider> virtualPanelProviders)
    {
        _virtualPanelProviders = virtualPanelProviders;
        _operationsService = operationsService;
        _clipboardOperationsService = clipboardOperationsService;
        _filesOperationsMediator = filesOperationsMediator;
        _dialogService = dialogService;
        _trashCanService = trashCanService;
        _archiveService = archiveService;
        _systemDialogService = systemDialogService;
        _openWithApplicationService = openWithApplicationService;
        _pathService = pathService;
        _logger = logger;
    }

    public bool CanBrowseAsVirtualPanel(string fullPath) =>
        _virtualPanelProviders.Any(provider => provider.CanBrowse(fullPath));

    public Task BrowseAsVirtualPanelAsync(string fullPath)
    {
        var provider = _virtualPanelProviders.FirstOrDefault(candidate => candidate.CanBrowse(fullPath)) ??
                       throw new InvalidOperationException($"No virtual panel provider supports '{fullPath}'.");
        var owner = _filesOperationsMediator.ActiveFilesPanelViewModel ??
                    throw new InvalidOperationException("No active file pane is available for browsing.");
        owner.UnselectAllCommand.Execute(null);
        IVirtualPanelViewModel panel = null;
        panel = provider.Create(fullPath, new VirtualPanelContext(
            () =>
            {
                if (ReferenceEquals(owner.VirtualPanel, panel))
                {
                    owner.VirtualPanel = null;
                    owner.Activate();
                }
            },
            () =>
            {
                owner.Activate();
                return _filesOperationsMediator.OutputDirectory;
            },
            async (prompt, initial) =>
            {
                var result = await _dialogService.ShowDialogAsync<TextInputDialogResult, TextInputNavigationParameter>(
                    nameof(TextInputDialogViewModel), new TextInputNavigationParameter("Copy", prompt, initial));
                return result?.Text;
            },
            path => _dialogService.ShowDialogAsync(nameof(FileViewerDialogViewModel),
                new FileViewerNavigationParameter(path))));
        owner.VirtualPanel = panel;
        return panel.LoadAsync();
    }

    public async Task PackAsync(string fullPath)
    {
        var dialogResult = await ShowPackDialogAsync(fullPath);
        if (dialogResult is not null)
        {
            await _archiveService.PackAsync(CreateFilesList(fullPath), dialogResult.ArchivePath,
                dialogResult.ArchiveType, dialogResult.CompressionLevel);
        }
    }

    public async Task OpenWithAsync(IFileSystemNodeOpeningBehavior behavior, string fullPath)
    {
        var dialogResult = await ShowOpenWithDialogAsync(fullPath);
        if (dialogResult is null)
        {
            return;
        }

        behavior.OpenWith(dialogResult.Application.ExecutePath,
            dialogResult.Application.Arguments, fullPath);

        if (dialogResult.IsDefaultApplication)
        {
            _openWithApplicationService.SaveSelectedApplication(dialogResult.FileExtension, dialogResult.Application);
        }
    }

    public async Task ExtractAsync(ExtractCommandType commandType, string fullPath)
    {
        if (!CheckIfNodeIsArchive(fullPath))
        {
            return;
        }

        switch (commandType)
        {
            case ExtractCommandType.CurrentDirectory:
                await _archiveService.ExtractAsync(fullPath);
                break;
            case ExtractCommandType.NewDirectory:
                await _archiveService.ExtractToNewDirectoryAsync(fullPath);
                break;
            case ExtractCommandType.SelectDirectory:
                var directory = await _systemDialogService.GetDirectoryAsync();
                if (!string.IsNullOrWhiteSpace(directory))
                {
                    await _archiveService.ExtractAsync(fullPath, directory);
                }

                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(commandType), commandType, null);
        }
    }

    public bool Rename(string fullName, string fullPath) =>
        !string.IsNullOrEmpty(fullName) && _operationsService.Rename(fullPath, fullName);

    public async Task RenameInDialogAsync(string fullPath)
    {
        var newPath = await ShowRenameDialogAsync(fullPath);
        if (newPath is not null)
        {
            _operationsService.Rename(fullPath, newPath);
        }
    }

    public Task CopyToClipboardAsync(string filePath) =>
        _clipboardOperationsService.CopyFilesAsync(CreateFilesList(filePath));

    public async Task DeleteAsync(string filePath)
    {
        var files = CreateFilesList(filePath);
        var result = await ShowRemoveConfirmationDialogAsync(files);
        if (result)
        {
            await _trashCanService.MoveToTrashAsync(files);
        }
    }

    public Task CopyAsync(string filePath) =>
        FileTransferWorkflow.RunAsync(CreateFilesList(filePath), false,
            _filesOperationsMediator, _dialogService, _operationsService);

    public Task MoveAsync(string filePath) =>
        FileTransferWorkflow.RunAsync(CreateFilesList(filePath), true,
            _filesOperationsMediator, _dialogService, _operationsService);

    public bool CheckIfNodeIsArchive(string filePath) => _archiveService.CheckIfNodeIsArchive(filePath);

    private async Task<CreateArchiveDialogResult> ShowPackDialogAsync(string fullPath)
    {
        var parameter = new CreateArchiveNavigationParameter(fullPath, true);

        return await _dialogService.ShowDialogAsync<CreateArchiveDialogResult, CreateArchiveNavigationParameter>(
            nameof(CreateArchiveDialogViewModel), parameter);
    }

    private async Task<OpenWithDialogResult> ShowOpenWithDialogAsync(string fullPath)
    {
        var fileExtension = _pathService.GetExtension(fullPath);
        var selectedApplication = _openWithApplicationService.GetSelectedApplication(fileExtension);
        var parameter = new OpenWithNavigationParameter(fileExtension, selectedApplication);

        return await _dialogService.ShowDialogAsync<OpenWithDialogResult, OpenWithNavigationParameter>(
            nameof(OpenWithDialogViewModel), parameter);
    }

    private async Task<string> ShowRenameDialogAsync(string fullPath)
    {
        var navigationParameter = new RenameNodeNavigationParameter(fullPath);
        var result = await _dialogService
            .ShowDialogAsync<RenameNodeDialogResult, RenameNodeNavigationParameter>(
                nameof(RenameNodeDialogViewModel), navigationParameter);

        return result?.NodeName;
    }

    private async Task<bool> ShowRemoveConfirmationDialogAsync(IReadOnlyList<string> files)
    {
        var navigationParameter = new NodesRemovingNavigationParameter(files);
        var result = await _dialogService
            .ShowDialogAsync<RemoveNodesConfirmationDialogResult, NodesRemovingNavigationParameter>(
                nameof(RemoveNodesConfirmationDialogViewModel), navigationParameter);

        return result?.IsConfirmed ?? false;
    }

    private static IReadOnlyList<string> CreateFilesList(string filePath) => new[] {filePath};
}