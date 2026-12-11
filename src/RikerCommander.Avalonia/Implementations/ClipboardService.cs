using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Input;
using Avalonia.Input.Platform;
using Avalonia.Platform.Storage;
using RikerCommander.Avalonia.Interfaces;

namespace RikerCommander.Avalonia.Implementations;

public class ClipboardService : IClipboardService
{
    private const string PreferredDropEffectName = "Preferred DropEffect";
    private const int DropEffectCopy = 1;
    private const int DropEffectMove = 2;

    private static readonly DataFormat<byte[]> PreferredDropEffectFormat =
        DataFormat.CreateBytesPlatformFormat(PreferredDropEffectName);

    private static TopLevel TopLevel
    {
        get
        {
            if (Application.Current?.ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop &&
                desktop.MainWindow is { } mainWindow)
            {
                return mainWindow;
            }

            throw new InvalidOperationException("The clipboard is unavailable before the main window is created.");
        }
    }

    private static IClipboard AvaloniaClipboard => TopLevel.Clipboard;

    public async Task<string> GetTextAsync() =>
        await AvaloniaClipboard.TryGetTextAsync() ?? string.Empty;

    public async Task<IReadOnlyList<string>> GetFilesAsync() =>
        ((await AvaloniaClipboard.TryGetFilesAsync()) ?? Array.Empty<IStorageItem>())
        .Select(item => item.Path.LocalPath)
        .Where(path => !string.IsNullOrWhiteSpace(path))
        .ToArray();

    public Task SetTextAsync(string text) => AvaloniaClipboard.SetTextAsync(text);

    public async Task SetFilesAsync(IReadOnlyList<string> files)
    {
        var storageItems = await ResolveStorageItemsAsync(files);
        if (storageItems.Count == 0)
        {
            await AvaloniaClipboard.ClearAsync();
            return;
        }

        await AvaloniaClipboard.SetFilesAsync(storageItems);
    }

    public async Task<bool> SetFilesAsync(IReadOnlyList<string> files, ClipboardDropEffect effect)
    {
        var storageItems = await ResolveStorageItemsAsync(files);
        if (storageItems.Count == 0)
        {
            return false;
        }

        var dataTransfer = new DataTransfer();
        foreach (var storageItem in storageItems)
        {
            dataTransfer.Add(DataTransferItem.CreateFile(storageItem));
        }

        var dropEffect = effect == ClipboardDropEffect.Move ? DropEffectMove : DropEffectCopy;
        dataTransfer.Add(DataTransferItem.Create(PreferredDropEffectFormat, BitConverter.GetBytes(dropEffect)));

        await AvaloniaClipboard.SetDataAsync(dataTransfer);

        return true;
    }

    public async Task<ClipboardFilesSnapshot> GetFilesSnapshotAsync()
    {
        var token = GetChangeToken();
        using var data = await AvaloniaClipboard.TryGetDataAsync();
        if (data is null)
        {
            return ClipboardFilesSnapshot.Empty with { ChangeToken = token };
        }

        var files = (await data.TryGetFilesAsync() ?? Array.Empty<IStorageItem>())
            .Select(item => item.Path.LocalPath)
            .Where(path => !string.IsNullOrWhiteSpace(path))
            .ToArray();
        if (files.Length == 0)
        {
            return ClipboardFilesSnapshot.Empty with { ChangeToken = token };
        }

        var effect = ClipboardDropEffect.Copy;
        foreach (var item in data.Items)
        {
            if (!item.Formats.Contains(PreferredDropEffectFormat))
            {
                continue;
            }

            if (await item.TryGetRawAsync(PreferredDropEffectFormat) is byte[] { Length: >= sizeof(int) } bytes &&
                (BitConverter.ToInt32(bytes, 0) & DropEffectMove) != 0)
            {
                effect = ClipboardDropEffect.Move;
            }

            break;
        }

        return new ClipboardFilesSnapshot(files, effect, token);
    }

    public async Task<bool> ClearIfUnchangedAsync(ClipboardFilesSnapshot expected)
    {
        if (expected is null || expected.Files.Count == 0)
        {
            return false;
        }

        var current = await GetFilesSnapshotAsync();
        var sameContent = current.Effect == expected.Effect && current.Files.SequenceEqual(expected.Files);
        var sameToken = expected.ChangeToken is null || current.ChangeToken is null ||
                        expected.ChangeToken == current.ChangeToken;
        if (!sameContent || !sameToken)
        {
            return false;
        }

        await AvaloniaClipboard.ClearAsync();

        return true;
    }

    private static long? GetChangeToken() =>
        OperatingSystem.IsWindows() ? GetClipboardSequenceNumber() : null;

    private static async Task<List<IStorageItem>> ResolveStorageItemsAsync(IReadOnlyList<string> files)
    {
        var storageProvider = TopLevel.StorageProvider;
        var storageItems = new List<IStorageItem>();

        foreach (var path in files.Where(path => !string.IsNullOrWhiteSpace(path)))
        {
            var uri = new Uri(path, UriKind.Absolute);
            IStorageItem item = await storageProvider.TryGetFileFromPathAsync(uri);
            item ??= await storageProvider.TryGetFolderFromPathAsync(uri);
            if (item is not null)
            {
                storageItems.Add(item);
            }
        }

        return storageItems;
    }

    [DllImport("user32.dll")]
    private static extern uint GetClipboardSequenceNumber();
}
