using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using RikerCommander.Avalonia.Interfaces;
using RikerCommander.Services.Abstractions;
using RikerCommander.Services.Abstractions.Operations;

namespace RikerCommander.Services.Windows;

public class WindowsClipboardOperationsService : IClipboardOperationsService
{
    private readonly IClipboardService _clipboardService;
    private readonly IOperationsService _operationsService;

    public WindowsClipboardOperationsService(
        IClipboardService clipboardService,
        IOperationsService operationsService)
    {
        _clipboardService = clipboardService;
        _operationsService = operationsService;
    }

    public Task CopyFilesAsync(IReadOnlyList<string> files) => _clipboardService.SetFilesAsync(files);

    public async Task<bool> CutFilesAsync(IReadOnlyList<string> files)
    {
        if (files is null || files.Count == 0)
        {
            return false;
        }

        return await _clipboardService.SetFilesAsync(files, ClipboardDropEffect.Move);
    }

    public async Task<bool> PasteFilesAsync(string destinationDirectory)
    {
        var snapshot = await _clipboardService.GetFilesSnapshotAsync();
        var files = snapshot?.Files;
        if (files is null || files.Count == 0)
        {
            return false;
        }

        var isMove = snapshot.Effect == ClipboardDropEffect.Move;
        ClipboardTransferValidator.Validate(files, destinationDirectory, isMove);
        if (!isMove)
        {
            return await _operationsService.CopyAsync(files, destinationDirectory);
        }

        var moved = await _operationsService.MoveAsync(files, destinationDirectory);
        if (moved)
        {
            // Never erase a newer clipboard: only clear if it still holds the moved files.
            await _clipboardService.ClearIfUnchangedAsync(snapshot);
        }

        return moved;
    }

    public async Task<bool> CanPasteAsync()
    {
        var files = await GetFilesAsync();

        return files.Any();
    }

    private async Task<IReadOnlyList<string>> GetFilesAsync()
    {
        var files = await _clipboardService.GetFilesAsync();

        return files ?? Array.Empty<string>();
    }
}