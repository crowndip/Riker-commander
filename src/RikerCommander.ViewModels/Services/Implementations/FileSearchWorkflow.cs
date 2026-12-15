using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using RikerCommander.ViewModels.Implementations.Dialogs;
using RikerCommander.ViewModels.Implementations.Dialogs.NavigationParameters;
using RikerCommander.ViewModels.Implementations.Dialogs.Results;
using RikerCommander.ViewModels.Interfaces.MainWindow.FilePanels;
using RikerCommander.ViewModels.Services.Interfaces;

namespace RikerCommander.ViewModels.Services.Implementations;

/// <summary>
/// Shared entry point for the advanced Find Files dialog. The source pane is captured before the modal dialog
/// opens and every follow-up action targets that pane even if the active pane changes meanwhile.
/// </summary>
public static class FileSearchWorkflow
{
    private static readonly TimeSpan LoadTimeout = TimeSpan.FromSeconds(5);

    public static async Task RunAsync(IFilesOperationsMediator mediator, IDialogService dialogs)
    {
        ArgumentNullException.ThrowIfNull(mediator);
        ArgumentNullException.ThrowIfNull(dialogs);
        var sourcePanel = mediator.ActiveFilesPanelViewModel;
        EnsureLocal(sourcePanel, mediator);
        var startDirectory = sourcePanel?.CurrentDirectory;
        if (string.IsNullOrWhiteSpace(startDirectory) || !Directory.Exists(startDirectory))
        {
            startDirectory = mediator.OutputDirectory;
        }

        var state = new FindFilesState();
        while (true)
        {
            var parameter = new FindFilesNavigationParameter(startDirectory, state);
            var result = await dialogs.ShowDialogAsync<FindFilesDialogResult, FindFilesNavigationParameter>(
                nameof(FindFilesDialogViewModel), parameter);
            if (result is null || result.Action == FindFilesAction.None)
            {
                return;
            }

            switch (result.Action)
            {
                case FindFilesAction.ViewFile:
                    try
                    {
                        await dialogs.ShowDialogAsync(nameof(FileViewerDialogViewModel),
                            new FileViewerNavigationParameter(result.Path));
                    }
                    finally
                    {
                        result.CleanupPreview?.Invoke();
                    }

                    continue;
                case FindFilesAction.ViewDatabaseTable:
                    await dialogs.ShowDialogAsync(nameof(TableViewerDialogViewModel),
                        new TableViewerNavigationParameter(result.Path, result.DatabaseTable));
                    continue;
                case FindFilesAction.GoToPath:
                    EnsureLocal(sourcePanel, mediator);
                    await GoToAsync(sourcePanel, result.Path);
                    return;
                case FindFilesAction.ShowResultsInPane:
                    EnsureLocal(sourcePanel, mediator);
                    await ShowResultsAsync(sourcePanel, result.Paths, result.SearchRoot);
                    return;
                default:
                    return;
            }
        }
    }

    private static async Task GoToAsync(IFilesPanelViewModel panel, string path)
    {
        if (panel is null)
        {
            return;
        }

        var directory = Directory.Exists(path) ? Path.GetDirectoryName(Path.TrimEndingDirectorySeparator(path)) :
            Path.GetDirectoryName(path);
        if (string.IsNullOrEmpty(directory))
        {
            directory = path;
        }

        panel.CurrentDirectory = directory;
        await WaitUntilLoadedAsync(panel);
        panel.SetSelectedPaths(new[] {path});
    }

    private static async Task ShowResultsAsync(IFilesPanelViewModel panel, IReadOnlyList<string> paths,
        string searchRoot)
    {
        if (panel is null || paths.Count == 0)
        {
            return;
        }

        var directories = paths
            .Select(p => Path.GetDirectoryName(Path.TrimEndingDirectorySeparator(p)) ?? p)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();
        var anchor = directories.Length == 1 ? directories[0] : searchRoot;
        panel.CurrentDirectory = anchor;
        await WaitUntilLoadedAsync(panel);

        if (directories.Length > 1)
        {
            // Results from several folders need the panel's recursive (branch) listing.
            panel.SearchViewModel.IsSearchEnabled = true;
            panel.SearchViewModel.SearchText = string.Empty;
            panel.SearchViewModel.IsRecursiveSearchEnabled = true;
            await WaitUntilLoadedAsync(panel);
        }

        await panel.ShowOnlyPathsAsync(paths);
    }

    private static async Task WaitUntilLoadedAsync(IFilesPanelViewModel panel)
    {
        await Task.Yield();
        var deadline = DateTime.UtcNow + LoadTimeout;
        while (panel.IsLoading && DateTime.UtcNow < deadline)
        {
            await Task.Delay(50);
        }
    }

    private static void EnsureLocal(IFilesPanelViewModel panel, IFilesOperationsMediator mediator)
    {
        if (panel?.HasVirtualPanel == true || panel is not null && ReferenceEquals(mediator.RemotePanelOwner, panel))
        {
            throw new InvalidOperationException(
                "Advanced search works on local folders. Leave the archive or remote pane first.");
        }
    }
}
