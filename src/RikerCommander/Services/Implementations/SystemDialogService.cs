using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Avalonia.Platform.Storage;
using RikerCommander.Avalonia.Interfaces;
using RikerCommander.ViewModels.Services.Interfaces;

namespace RikerCommander.Services.Implementations;

public class SystemDialogService : ISystemDialogService
{
    private readonly IMainWindowProvider _mainWindowProvider;

    public SystemDialogService(IMainWindowProvider mainWindowProvider)
    {
        _mainWindowProvider = mainWindowProvider;
    }

    public async Task<string> GetDirectoryAsync(string initialDirectory = null)
    {
        var window = _mainWindowProvider.GetMainWindow();
        var start = await GetFolderAsync(window.StorageProvider, initialDirectory);
        var folders = await window.StorageProvider.OpenFolderPickerAsync(new FolderPickerOpenOptions
        {
            AllowMultiple = false,
            SuggestedStartLocation = start,
            Title = "Select directory"
        });

        return folders.FirstOrDefault()?.Path.LocalPath;
    }

    public async Task<string> GetFileAsync(string initialFile = null)
    {
        var window = _mainWindowProvider.GetMainWindow();
        var start = await GetFolderAsync(window.StorageProvider, Path.GetDirectoryName(initialFile));
        var file = await window.StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
        {
            SuggestedFileName = Path.GetFileName(initialFile),
            SuggestedStartLocation = start,
            Title = "Select file"
        });

        return file?.Path.LocalPath;
    }

    public async Task<string> OpenFileAsync(string initialFile = null)
    {
        var window = _mainWindowProvider.GetMainWindow();
        var start = await GetFolderAsync(window.StorageProvider, Path.GetDirectoryName(initialFile));
        var files = await window.StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            AllowMultiple = false,
            SuggestedStartLocation = start,
            Title = "Open file"
        });

        return files.FirstOrDefault()?.Path.LocalPath;
    }

    private static async Task<IStorageFolder> GetFolderAsync(IStorageProvider provider, string path)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            return null;
        }

        return await provider.TryGetFolderFromPathAsync(new Uri(Path.GetFullPath(path)));
    }
}