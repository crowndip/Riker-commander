using System;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Input;
using RikerCommander.Services.Abstractions;
using RikerCommander.Services.Abstractions.Archive;
using RikerCommander.ViewModels.Implementations.Dialogs;
using RikerCommander.ViewModels.Implementations.Dialogs.NavigationParameters;
using RikerCommander.ViewModels.Implementations.Dialogs.Results;
using RikerCommander.ViewModels.Interfaces.MainWindow.Operations;
using RikerCommander.ViewModels.Services.Implementations;
using RikerCommander.ViewModels.Services.Interfaces;
using ReactiveUI.Reactive;

namespace RikerCommander.ViewModels.Implementations.MainWindow.Operations;

public class TopOperationsViewModel : ViewModelBase, ITopOperationsViewModel
{
    private readonly ITerminalService _terminalService;
    private readonly IDirectoryService _directoryService;
    private readonly IFilesOperationsMediator _filesOperationsMediator;
    private readonly IDialogService _dialogService;
    private readonly IPathService _pathService;
    private readonly IArchiveService _archiveService;
    private readonly INodesSelectionService _nodesSelectionService;
    private readonly ISystemDialogService _systemDialogService;
    private readonly IAppearanceSettingsService _appearanceSettingsService;

    public ICommand PackCommand { get; }

    public ICommand ExtractCommand { get; }

    public ICommand SearchCommand { get; }

    public ICommand OpenTerminalCommand { get; }

    public bool KeyboardShortcutIsVisible 
    { 
        get
        {
            return _appearanceSettingsService.GetAppearanceSettings().ShowKeyboardShortcuts;
        }
    }
    
    public TopOperationsViewModel(
        ITerminalService terminalService,
        IDirectoryService directoryService,
        IFilesOperationsMediator filesOperationsMediator,
        IDialogService dialogService,
        IPathService pathService,
        IArchiveService archiveService,
        INodesSelectionService nodesSelectionService,
        ISystemDialogService systemDialogService,
        IAppearanceSettingsService appearanceSettingsService)
    {
        _terminalService = terminalService;
        _directoryService = directoryService;
        _filesOperationsMediator = filesOperationsMediator;
        _dialogService = dialogService;
        _pathService = pathService;
        _archiveService = archiveService;
        _nodesSelectionService = nodesSelectionService;
        _systemDialogService = systemDialogService;
        _appearanceSettingsService = appearanceSettingsService;

        PackCommand = ReactiveCommand.CreateFromTask(PackAsync);
        ExtractCommand = ReactiveCommand.CreateFromTask(ExtractAsync);
        SearchCommand = ReactiveCommand.CreateFromTask(SearchAsync);
        OpenTerminalCommand = ReactiveCommand.Create(OpenTerminal);
    }

    private async Task PackAsync()
    {
        EnsureLocalPanel();
        var selectedNodes = _nodesSelectionService
            .SelectedNodes
            .ToArray();
        if (!selectedNodes.Any())
        {
            return;
        }

        var defaultPath = _pathService.Combine(_directoryService.SelectedDirectory, selectedNodes.First());
        var parameter = new CreateArchiveNavigationParameter(defaultPath, selectedNodes.Length == 1);
        var dialogResult = await _dialogService.ShowDialogAsync<CreateArchiveDialogResult, CreateArchiveNavigationParameter>(
            nameof(CreateArchiveDialogViewModel), parameter);
        if (dialogResult is null)
        {
            return;
        }

        EnsureLocalPanel();
        await _archiveService.PackAsync(selectedNodes, dialogResult.ArchivePath, dialogResult.ArchiveType,
            dialogResult.CompressionLevel);
    }

    private async Task ExtractAsync()
    {
        EnsureLocalPanel();
        var selectedArchives = _nodesSelectionService
            .SelectedNodes
            .Where(_archiveService.CheckIfNodeIsArchive)
            .ToArray();
        if (!selectedArchives.Any())
        {
            return;
        }

        var directory = await _systemDialogService.GetDirectoryAsync();
        if (string.IsNullOrWhiteSpace(directory))
        {
            return;
        }

        foreach (var archive in selectedArchives)
        {
            var entries = await _archiveService.ListEntriesAsync(archive);
            var parameter = new ExtractArchiveNavigationParameter(archive, entries);
            var result = await _dialogService.ShowDialogAsync<ExtractArchiveDialogResult, ExtractArchiveNavigationParameter>(
                nameof(ExtractArchiveDialogViewModel), parameter);
            if (result?.SelectedEntries?.Any() != true)
            {
                continue;
            }

            EnsureLocalPanel();
            await _archiveService.ExtractSelectedAsync(archive, directory, result.SelectedEntries);
        }
    }

    private Task SearchAsync()
    {
        EnsureLocalPanel();
        return FileSearchWorkflow.RunAsync(_filesOperationsMediator, _dialogService);
    }

    private void OpenTerminal()
    {
        EnsureLocalPanel();
        _terminalService.Open(_directoryService.SelectedDirectory);
    }

    private void EnsureLocalPanel()
    {
        var active = _filesOperationsMediator.ActiveFilesPanelViewModel;
        if (active?.HasVirtualPanel == true || active is not null &&
            ReferenceEquals(_filesOperationsMediator.RemotePanelOwner, active))
        {
            throw new InvalidOperationException("This quick action requires an active local file pane.");
        }
    }
}