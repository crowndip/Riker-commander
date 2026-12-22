using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Input;
using RikerCommander.Services.Abstractions;
using RikerCommander.ViewModels.Implementations.Dialogs.NavigationParameters;
using RikerCommander.ViewModels.Implementations.Menu;
using RikerCommander.ViewModels.Services.Interfaces;
using ReactiveUI.Binding.Reactive;
using ReactiveUI.Reactive;

namespace RikerCommander.ViewModels.Implementations.Dialogs;

/// <summary>
/// Total Commander-style "Search for duplicate files". Scanning is review-first:
/// results are only grouped and displayed, nothing is ever deleted automatically.
/// Deletion requires explicit row selection and moves files to the recycle bin.
/// </summary>
public sealed class DuplicateFinderDialogViewModel : ParameterizedDialogViewModelBase<DuplicateFinderNavigationParameter>
{
    private readonly ITrashCanService _trashCanService;
    private readonly ISystemDialogService _systemDialogService;
    private IReadOnlyList<string> _searchPaths = Array.Empty<string>();
    private bool _includeSubdirectories = true;
    private bool _verifyByteForByte;
    private string _minimumSizeBytesText = "1";
    private bool _isBusy;
    private string _statusMessage = string.Empty;
    private string _exportDirectory = string.Empty;
    private string _exportFileName = "duplicate-files-report.txt";
    private CancellationTokenSource _cancellation;

    public ObservableCollection<DuplicateFinderRow> Rows { get; } = new();

    public ICommand ScanCommand { get; }

    public ICommand CancelCommand { get; }

    public ICommand SelectAllButFirstInEachGroupCommand { get; }

    public ICommand SelectNoneCommand { get; }

    public ICommand MoveSelectedToTrashCommand { get; }

    public ICommand BrowseExportDirectoryCommand { get; }

    public ICommand ExportCommand { get; }

    public bool IncludeSubdirectories
    {
        get => _includeSubdirectories;
        set => this.RaiseAndSetIfChanged(ref _includeSubdirectories, value);
    }

    public bool VerifyByteForByte
    {
        get => _verifyByteForByte;
        set => this.RaiseAndSetIfChanged(ref _verifyByteForByte, value);
    }

    public string MinimumSizeBytesText
    {
        get => _minimumSizeBytesText;
        set => this.RaiseAndSetIfChanged(ref _minimumSizeBytesText, value);
    }

    public bool IsBusy
    {
        get => _isBusy;
        private set => this.RaiseAndSetIfChanged(ref _isBusy, value);
    }

    public string StatusMessage
    {
        get => _statusMessage;
        private set => this.RaiseAndSetIfChanged(ref _statusMessage, value);
    }

    public string ExportDirectory
    {
        get => _exportDirectory;
        set => this.RaiseAndSetIfChanged(ref _exportDirectory, value);
    }

    public string ExportFileName
    {
        get => _exportFileName;
        set => this.RaiseAndSetIfChanged(ref _exportFileName, value);
    }

    public DuplicateFinderDialogViewModel(
        ITrashCanService trashCanService,
        ISystemDialogService systemDialogService = null)
    {
        _trashCanService = trashCanService;
        _systemDialogService = systemDialogService;

        var canRun = this.WhenAnyValue(viewModel => viewModel.IsBusy, busy => !busy);
        ScanCommand = ReactiveCommand.CreateFromTask(ScanAsync, canRun);
        CancelCommand = ReactiveCommand.Create(() => _cancellation?.Cancel());
        SelectAllButFirstInEachGroupCommand = ReactiveCommand.Create(() => SetSelection(row => !row.IsFirstInGroup));
        SelectNoneCommand = ReactiveCommand.Create(() => SetSelection(_ => false));
        MoveSelectedToTrashCommand = ReactiveCommand.CreateFromTask(MoveSelectedToTrashAsync, canRun);
        BrowseExportDirectoryCommand = ReactiveCommand.CreateFromTask(BrowseExportDirectoryAsync);
        ExportCommand = ReactiveCommand.CreateFromTask(ExportAsync, canRun);
    }

    public override void Activate(DuplicateFinderNavigationParameter parameter)
    {
        _searchPaths = parameter?.SearchPaths is {Count: > 0}
            ? parameter.SearchPaths
            : Array.Empty<string>();
        ExportDirectory = _searchPaths.FirstOrDefault(Directory.Exists) ?? string.Empty;
        Rows.Clear();
        StatusMessage = _searchPaths.Count == 0
            ? "No search location was supplied."
            : $"Ready to scan {_searchPaths.Count} location(s). Press Scan to find duplicates.";
    }

    private async Task ScanAsync()
    {
        if (_searchPaths.Count == 0)
        {
            StatusMessage = "No search location was supplied.";
            return;
        }

        if (!long.TryParse(MinimumSizeBytesText, out var minimumSizeBytes) || minimumSizeBytes < 0)
        {
            StatusMessage = "Enter a non-negative minimum file size in bytes.";
            return;
        }

        _cancellation?.Dispose();
        _cancellation = new CancellationTokenSource();
        var cancellationToken = _cancellation.Token;
        IsBusy = true;
        Rows.Clear();
        StatusMessage = "Scanning…";
        try
        {
            var groups = await Task.Run(() =>
            {
                var selection = FileSystemAnalysis.EnumerateFiles(
                    _searchPaths,
                    IncludeSubdirectories,
                    FileSystemAnalysis.DefaultMaximumEntries,
                    cancellationToken);
                var duplicateGroups = DuplicateFinderPlanner.Build(
                    selection.Files,
                    Math.Max(1, minimumSizeBytes),
                    VerifyByteForByte,
                    cancellationToken);
                return (selection, duplicateGroups);
            }, cancellationToken);

            PopulateRows(groups.duplicateGroups);
            var reclaimable = groups.duplicateGroups.Sum(group => group.ReclaimableBytes);
            StatusMessage = groups.duplicateGroups.Count == 0
                ? "No duplicate files were found."
                : $"Found {groups.duplicateGroups.Count:N0} duplicate group(s), " +
                  $"{Rows.Count:N0} file(s), {FormatBytes(reclaimable)} reclaimable.";
            if (groups.selection.SkippedEntries > 0 || groups.selection.IsTruncated)
            {
                StatusMessage += $" Scan incomplete: {groups.selection.SkippedEntries} entries skipped" +
                                 (groups.selection.IsTruncated
                                     ? $"; stopped at {FileSystemAnalysis.DefaultMaximumEntries:N0} entries."
                                     : ".");
            }
        }
        catch (OperationCanceledException)
        {
            StatusMessage = "Scan cancelled.";
        }
        catch (Exception exception)
        {
            StatusMessage = $"Scan failed: {exception.Message}";
        }
        finally
        {
            IsBusy = false;
        }
    }

    private void PopulateRows(IReadOnlyList<DuplicateFinderGroup> groups)
    {
        for (var groupIndex = 0; groupIndex < groups.Count; groupIndex++)
        {
            var group = groups[groupIndex];
            var orderedByAge = group.Entries.OrderBy(entry => entry.LastWriteTimeUtc).ToArray();
            for (var entryIndex = 0; entryIndex < orderedByAge.Length; entryIndex++)
            {
                var entry = orderedByAge[entryIndex];
                Rows.Add(new DuplicateFinderRow(
                    groupIndex + 1,
                    entry.Path,
                    group.SizeBytes,
                    entry.LastWriteTimeUtc,
                    group.Hash,
                    isFirstInGroup: entryIndex == 0));
            }
        }
    }

    private void SetSelection(Func<DuplicateFinderRow, bool> selector)
    {
        foreach (var row in Rows)
        {
            row.IsSelected = selector(row);
        }
    }

    private async Task MoveSelectedToTrashAsync()
    {
        var selected = Rows.Where(row => row.IsSelected).ToArray();
        if (selected.Length == 0)
        {
            StatusMessage = "No duplicate files are selected.";
            return;
        }

        IsBusy = true;
        try
        {
            var paths = selected.Select(row => row.FullPath).ToArray();
            var succeeded = await _trashCanService.MoveToTrashAsync(paths);
            if (!succeeded)
            {
                StatusMessage = "The recycle bin operation was not completed.";
                return;
            }

            foreach (var row in selected)
            {
                Rows.Remove(row);
            }

            RenumberSingleRemainingGroups();
            StatusMessage = $"Moved {selected.Length:N0} file(s) to the recycle bin.";
        }
        catch (Exception exception)
        {
            StatusMessage = $"Unable to move the selected files to the recycle bin: {exception.Message}";
        }
        finally
        {
            IsBusy = false;
        }
    }

    private void RenumberSingleRemainingGroups()
    {
        // A group that no longer has at least two members is not a duplicate
        // anymore once one side has been removed from disk; drop its row(s).
        var remainingByGroup = Rows.GroupBy(row => row.GroupNumber)
            .Where(group => group.Count() < 2)
            .SelectMany(group => group)
            .ToArray();
        foreach (var row in remainingByGroup)
        {
            Rows.Remove(row);
        }
    }

    private async Task BrowseExportDirectoryAsync()
    {
        if (_systemDialogService is null)
        {
            throw new InvalidOperationException("The folder picker is unavailable.");
        }

        var directory = await _systemDialogService.GetDirectoryAsync(ExportDirectory);
        if (!string.IsNullOrWhiteSpace(directory))
        {
            ExportDirectory = directory;
        }
    }

    private async Task ExportAsync()
    {
        if (Rows.Count == 0)
        {
            StatusMessage = "There are no results to export.";
            return;
        }

        if (string.IsNullOrWhiteSpace(ExportDirectory) || !Directory.Exists(ExportDirectory))
        {
            StatusMessage = "Choose an existing export folder first.";
            return;
        }

        if (string.IsNullOrWhiteSpace(ExportFileName) || Path.GetFileName(ExportFileName) != ExportFileName)
        {
            StatusMessage = "Enter an export file name without a directory path.";
            return;
        }

        var path = Path.Combine(ExportDirectory, ExportFileName);
        var lines = new List<string>();
        foreach (var group in Rows.GroupBy(row => row.GroupNumber).OrderBy(group => group.Key))
        {
            var first = group.First();
            lines.Add($"Group {group.Key} - {FormatBytes(first.SizeBytes)} each - hash {first.Hash}");
            lines.AddRange(group.Select(row => $"  {(row.IsFirstInGroup ? "[keep]  " : "[dupe]  ")}{row.FullPath}"));
            lines.Add(string.Empty);
        }

        await File.WriteAllLinesAsync(path, lines);
        StatusMessage = $"Exported {Rows.Count:N0} file(s) to {path}.";
    }

    private static string FormatBytes(long bytes)
    {
        string[] units = {"B", "KB", "MB", "GB", "TB"};
        double value = bytes;
        var unitIndex = 0;
        while (value >= 1024 && unitIndex < units.Length - 1)
        {
            value /= 1024;
            unitIndex++;
        }

        return $"{value:0.##} {units[unitIndex]}";
    }
}
