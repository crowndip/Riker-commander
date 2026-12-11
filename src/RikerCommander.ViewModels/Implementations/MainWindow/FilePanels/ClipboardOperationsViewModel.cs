using System;
using System.Threading.Tasks;
using System.Windows.Input;
using RikerCommander.Services.Abstractions;
using RikerCommander.ViewModels.Interfaces.MainWindow.FilePanels;
using RikerCommander.ViewModels.Services.Interfaces;
using ReactiveUI.Reactive;

namespace RikerCommander.ViewModels.Implementations.MainWindow.FilePanels;

public class ClipboardOperationsViewModel : ViewModelBase, IClipboardOperationsViewModel
{
    private readonly IClipboardOperationsService _clipboardOperationsService;
    private readonly INodesSelectionService _nodesSelectionService;
    private readonly IDirectoryService _directoryService;
    private readonly IFilesOperationsMediator _filesOperationsMediator;

    public ICommand CopyToClipboardCommand { get; }

    public ICommand CutToClipboardCommand { get; }

    public ICommand PasteFromClipboardCommand { get; }

    public ClipboardOperationsViewModel(
        IClipboardOperationsService clipboardOperationsService,
        INodesSelectionService nodesSelectionService,
        IDirectoryService directoryService,
        IFilesOperationsMediator filesOperationsMediator = null)
    {
        _clipboardOperationsService = clipboardOperationsService;
        _nodesSelectionService = nodesSelectionService;
        _directoryService = directoryService;
        _filesOperationsMediator = filesOperationsMediator;

        CopyToClipboardCommand = ReactiveCommand.CreateFromTask(CopyToClipboardAsync);
        CutToClipboardCommand = ReactiveCommand.CreateFromTask(CutToClipboardAsync);
        PasteFromClipboardCommand = ReactiveCommand.CreateFromTask(PasteFromClipboardAsync);
    }

    public async Task<bool> CanPasteAsync() => await _clipboardOperationsService.CanPasteAsync();

    private async Task CopyToClipboardAsync()
    {
        EnsureLocalClipboardAllowed();

        var selectedNodes = _nodesSelectionService.SelectedNodes;
        await _clipboardOperationsService.CopyFilesAsync(selectedNodes);
    }

    private async Task CutToClipboardAsync()
    {
        EnsureLocalClipboardAllowed();

        var selectedNodes = _nodesSelectionService.SelectedNodes;
        if (selectedNodes is { Count: > 0 })
        {
            await _clipboardOperationsService.CutFilesAsync(selectedNodes);
        }
    }

    private async Task PasteFromClipboardAsync()
    {
        EnsureLocalClipboardAllowed();

        // Captured before awaiting so a panel or directory change cannot redirect the paste.
        var destination = _directoryService.SelectedDirectory;
        await _clipboardOperationsService.PasteFilesAsync(destination);
    }

    // Shortcuts must not act on a hidden local panel while an inactive, archive or remote panel is
    // what the user sees and selected; failing loudly lets the standard error handler report it.
    private void EnsureLocalClipboardAllowed()
    {
        var active = _filesOperationsMediator?.ActiveFilesPanelViewModel;
        if (active is null)
        {
            return;
        }

        if (!ReferenceEquals(active.ClipboardOperationsViewModel, this))
        {
            throw new InvalidOperationException("Clipboard commands are only available in the active file panel.");
        }

        if (active.HasArchivePanel)
        {
            throw new InvalidOperationException("Clipboard commands are not available while an archive panel is shown.");
        }

        if (ReferenceEquals(_filesOperationsMediator.RemotePanelOwner, active) &&
            _filesOperationsMediator.RemotePanelViewModel is not null)
        {
            throw new InvalidOperationException("Clipboard commands are not available while a remote panel is shown.");
        }
    }
}