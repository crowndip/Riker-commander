using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using RikerCommander.Avalonia.Interfaces;
using RikerCommander.Services.Abstractions;
using RikerCommander.Services.Abstractions.Operations;
using RikerCommander.Services.Environment.Interfaces;

namespace RikerCommander.Services.AllPlatforms;

public class UnixClipboardOperationsService : IClipboardOperationsService
{
    private const string UrlPrefix = "file://";

    private readonly IClipboardService _clipboardService;
    private readonly IOperationsService _operationsService;
    private readonly IEnvironmentService _environmentService;
    private string _pendingCutText;

    public UnixClipboardOperationsService(
        IClipboardService clipboardService,
        IOperationsService operationsService,
        IEnvironmentService environmentService)
    {
        _clipboardService = clipboardService;
        _operationsService = operationsService;
        _environmentService = environmentService;
    }

    public async Task CopyFilesAsync(IReadOnlyList<string> files)
    {
        _pendingCutText = null;
        await _clipboardService.SetTextAsync(ToClipboardText(files));
    }

    public async Task<bool> CutFilesAsync(IReadOnlyList<string> files)
    {
        if (files is null || files.Count == 0)
        {
            return false;
        }

        // The text clipboard has no drop effect, so the cut is remembered together with the exact
        // text placed on the clipboard; it is honored only while the clipboard still holds that text.
        var text = ToClipboardText(files);
        await _clipboardService.SetTextAsync(text);
        _pendingCutText = text;

        return true;
    }

    public async Task<bool> PasteFilesAsync(string destinationDirectory)
    {
        var text = await _clipboardService.GetTextAsync();
        var files = ParseFiles(text);
        if (files.Count == 0)
        {
            return false;
        }

        var isMove = _pendingCutText is not null && text == _pendingCutText;
        ClipboardTransferValidator.Validate(files, destinationDirectory, isMove);
        if (!isMove)
        {
            _pendingCutText = null;

            return await _operationsService.CopyAsync(files, destinationDirectory);
        }

        var moved = await _operationsService.MoveAsync(files, destinationDirectory);
        if (moved)
        {
            _pendingCutText = null;
            if (await _clipboardService.GetTextAsync() == text)
            {
                await _clipboardService.SetTextAsync(string.Empty);
            }
        }

        return moved;
    }

    public async Task<bool> CanPasteAsync()
    {
        var files = await GetFilesAsync();

        return files.Any();
    }

    private async Task<IReadOnlyList<string>> GetFilesAsync() =>
        ParseFiles(await _clipboardService.GetTextAsync());

    private string ToClipboardText(IReadOnlyList<string> files) =>
        string.Join(_environmentService.NewLine, files.Select(f => UrlPrefix + f));

    private IReadOnlyList<string> ParseFiles(string selectedFilesString)
    {
        if (string.IsNullOrWhiteSpace(selectedFilesString))
        {
            return Array.Empty<string>();
        }

        var startIndex = UrlPrefix.Length;

        return selectedFilesString
            .Split(_environmentService.NewLine)
            .Where(t => t.StartsWith(UrlPrefix))
            .Select(f => f[startIndex..])
            .ToArray();
    }
}