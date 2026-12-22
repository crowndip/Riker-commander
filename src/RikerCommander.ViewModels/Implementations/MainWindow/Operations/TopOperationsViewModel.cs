using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Input;
using RikerCommander.Services.Abstractions;
using RikerCommander.Services.Abstractions.Archive;
using RikerCommander.Services.Abstractions.Models.Archive;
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
    private string _lastListPassword;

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
            IReadOnlyList<ArchiveEntryInfo> entries;
            try
            {
                entries = await ListEntriesWithPasswordRetryAsync(archive);
            }
            catch (Exception exception) when (exception is not OutOfMemoryException and not StackOverflowException)
            {
                continue;
            }

            var parameter = new ExtractArchiveNavigationParameter(archive, entries);
            var result = await _dialogService.ShowDialogAsync<ExtractArchiveDialogResult, ExtractArchiveNavigationParameter>(
                nameof(ExtractArchiveDialogViewModel), parameter);
            if (result?.SelectedEntries?.Any() != true)
            {
                continue;
            }

            EnsureLocalPanel();
            var password = result.Password ?? _lastListPassword;
            await _archiveService.ExtractSelectedAsync(archive, directory, result.SelectedEntries, password);
        }
    }

    // AES-encrypted ZIPs can require a password to parse headers before any entry can be
    // listed, not only to decrypt content, so listing must be retried the same way extraction is.
    private async Task<IReadOnlyList<ArchiveEntryInfo>> ListEntriesWithPasswordRetryAsync(string archive)
    {
        _lastListPassword = null;
        try
        {
            return await _archiveService.ListEntriesAsync(archive);
        }
        catch (Exception exception) when (IsPasswordRelated(exception))
        {
            var result = await _dialogService.ShowDialogAsync<TextInputDialogResult, TextInputNavigationParameter>(
                nameof(TextInputDialogViewModel),
                new TextInputNavigationParameter(
                    "Encrypted archive",
                    $"'{System.IO.Path.GetFileName(archive)}' is password protected. Enter the password to list its contents:",
                    allowEmpty: true));
            if (string.IsNullOrEmpty(result?.Text))
            {
                throw;
            }

            _lastListPassword = result.Text;
            return await _archiveService.ListEntriesAsync(archive, _lastListPassword);
        }
    }

    private static bool IsPasswordRelated(Exception exception) =>
        exception is System.Security.Cryptography.CryptographicException ||
        (exception.Message?.Contains("password", StringComparison.OrdinalIgnoreCase) ?? false);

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