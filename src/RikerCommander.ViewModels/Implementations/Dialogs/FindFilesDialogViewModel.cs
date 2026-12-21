using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Input;
using RikerCommander.Services.Abstractions;
using RikerCommander.Services.Abstractions.AdvancedSearch;
using RikerCommander.ViewModels.Implementations.Dialogs.NavigationParameters;
using RikerCommander.ViewModels.Implementations.Dialogs.Results;
using RikerCommander.ViewModels.Services.Interfaces;
using ReactiveUI.Reactive;
using ReactiveUI.SourceGenerators;

namespace RikerCommander.ViewModels.Implementations.Dialogs;

/// <summary>
/// Advanced, local-only Find Files dialog. The compact quick filter of the panes is separate.
/// </summary>
public sealed partial class FindFilesDialogViewModel
    : ParameterizedDialogViewModelBase<FindFilesDialogResult, FindFilesNavigationParameter>
{
    public const long MaximumPreviewBytes = 32L * 1024 * 1024;

    private readonly IAdvancedSearchService _searchService;
    private readonly IResourceOpeningService _resourceOpeningService;
    private readonly ISystemDialogService _systemDialogService;
    private readonly ConcurrentQueue<AdvancedSearchResult> _pending = new();
    private readonly object _drainLock = new();
    private FindFilesNavigationParameter _parameter;
    private CancellationTokenSource _cancellation;
    private Task _searchCompletion = Task.CompletedTask;

    [Reactive] private string _rootDirectory = string.Empty;
    [Reactive] private string _nameMasks = string.Empty;
    [Reactive] private bool _nameCaseSensitive;
    [Reactive] private bool _includeSubdirectories = true;
    [Reactive] private bool _includeDirectories;
    [Reactive] private bool _searchArchives;
    [Reactive] private bool _searchSqliteDatabases;
    [Reactive] private string _contentText = string.Empty;
    [Reactive] private bool _contentCaseSensitive;
    [Reactive] private AdvancedSearchTextEncoding _contentEncoding;
    [Reactive] private string _minSize = string.Empty;
    [Reactive] private string _maxSize = string.Empty;
    [Reactive] private SizeUnit _minSizeUnit;
    [Reactive] private SizeUnit _maxSizeUnit;
    [Reactive] private string _dateFrom = string.Empty;
    [Reactive] private string _dateTo = string.Empty;
    [Reactive] private int _dateFieldIndex;
    [Reactive] private AttributeChoice _readOnlyFilter;
    [Reactive] private AttributeChoice _hiddenFilter;
    [Reactive] private AttributeChoice _systemFilter;
    [Reactive] private AttributeChoice _archiveFilter;
    [Reactive] private FindFilesResultItem _selectedResult;
    [Reactive] private string _statusMessage = string.Empty;
    [Reactive] private string _validationError = string.Empty;
    [Reactive] private bool _isSearching;

    public FindFilesDialogViewModel(
        IAdvancedSearchService searchService,
        IResourceOpeningService resourceOpeningService,
        ISystemDialogService systemDialogService)
    {
        _searchService = searchService;
        _resourceOpeningService = resourceOpeningService;
        _systemDialogService = systemDialogService;
        SearchCommand = ReactiveCommand.CreateFromTask(SearchAsync);
        StopCommand = ReactiveCommand.Create(CancelSearch);
        BrowseCommand = ReactiveCommand.CreateFromTask(BrowseAsync);
        OpenCommand = ReactiveCommand.Create(OpenSelected);
        ViewCommand = ReactiveCommand.CreateFromTask(ViewSelectedAsync);
        GoToCommand = ReactiveCommand.Create(GoToSelected);
        ShowInPaneCommand = ReactiveCommand.CreateFromTask(ShowResultsInPaneAsync);
    }

    public BulkObservableCollection<FindFilesResultItem> Results { get; } = new();

    public ObservableCollection<string> Issues { get; } = new();

    public IReadOnlyList<SizeUnit> SizeUnits { get; } = Enum.GetValues<SizeUnit>();

    public IReadOnlyList<AttributeChoice> AttributeChoices { get; } = Enum.GetValues<AttributeChoice>();

    public IReadOnlyList<string> DateFields { get; } = new[] {"Modified", "Created", "Accessed"};

    public IReadOnlyList<AdvancedSearchTextEncoding> ContentEncodings { get; } =
        Enum.GetValues<AdvancedSearchTextEncoding>();

    public ICommand SearchCommand { get; }

    public ICommand StopCommand { get; }

    public ICommand BrowseCommand { get; }

    public ICommand OpenCommand { get; }

    public ICommand ViewCommand { get; }

    public ICommand GoToCommand { get; }

    public ICommand ShowInPaneCommand { get; }

    public override void Activate(FindFilesNavigationParameter parameter)
    {
        _parameter = parameter;
        RootDirectory = parameter.StartDirectory ?? string.Empty;
        if (parameter.State.HasValue)
        {
            Restore(parameter.State);
        }
    }

    public void CancelSearch()
    {
        if (_cancellation is { IsCancellationRequested: false } cancellation)
        {
            cancellation.Cancel();
            StatusMessage = "Stopping...";
        }
    }

    public bool TryBuildCriteria(out AdvancedSearchCriteria criteria, out string error)
    {
        criteria = null;
        if (!TryParseSize(MinSize, MinSizeUnit, "Minimum size", out var min, out error) ||
            !TryParseSize(MaxSize, MaxSizeUnit, "Maximum size", out var max, out error) ||
            !TryParseDate(DateFrom, false, "'From' date", out var from, out error) ||
            !TryParseDate(DateTo, true, "'To' date", out var to, out error))
        {
            return false;
        }

        FileAttributes required = 0;
        FileAttributes excluded = 0;
        Apply(ReadOnlyFilter, FileAttributes.ReadOnly, ref required, ref excluded);
        Apply(HiddenFilter, FileAttributes.Hidden, ref required, ref excluded);
        Apply(SystemFilter, FileAttributes.System, ref required, ref excluded);
        Apply(ArchiveFilter, FileAttributes.Archive, ref required, ref excluded);

        var candidate = new AdvancedSearchCriteria
        {
            RootDirectory = (RootDirectory ?? string.Empty).Trim(),
            NameMasks = NameMasks ?? string.Empty,
            NameCaseSensitive = NameCaseSensitive,
            IncludeSubdirectories = IncludeSubdirectories,
            IncludeDirectories = IncludeDirectories,
            ContentText = ContentText ?? string.Empty,
            ContentCaseSensitive = ContentCaseSensitive,
            ContentEncoding = ContentEncoding,
            MinSizeBytes = min,
            MaxSizeBytes = max,
            DateField = (AdvancedSearchDateField) Math.Clamp(DateFieldIndex, 0, 2),
            DateFrom = from,
            DateTo = to,
            RequiredAttributes = required,
            ExcludedAttributes = excluded,
            SearchArchives = SearchArchives,
            SearchSqliteDatabases = SearchSqliteDatabases
        };
        error = candidate.Validate();
        if (error == null && !Directory.Exists(candidate.RootDirectory))
        {
            error = "The directory to search in does not exist.";
        }

        if (error != null)
        {
            return false;
        }

        criteria = candidate;
        return true;
    }

    private static void Apply(AttributeChoice choice, FileAttributes flag, ref FileAttributes required,
        ref FileAttributes excluded)
    {
        if (choice == AttributeChoice.Set)
        {
            required |= flag;
        }
        else if (choice == AttributeChoice.NotSet)
        {
            excluded |= flag;
        }
    }

    private static bool TryParseSize(string text, SizeUnit unit, string label, out long? value, out string error)
    {
        value = null;
        error = null;
        if (string.IsNullOrWhiteSpace(text))
        {
            return true;
        }

        if (!decimal.TryParse(text.Trim(), NumberStyles.Number, CultureInfo.CurrentCulture, out var number) ||
            number < 0)
        {
            error = $"{label} must be a non-negative number.";
            return false;
        }

        var multiplier = 1L << (10 * (int) unit);
        try
        {
            value = checked((long) Math.Floor(number * multiplier));
        }
        catch (OverflowException)
        {
            error = $"{label} is too large.";
            return false;
        }

        return true;
    }

    private static bool TryParseDate(string text, bool endOfPeriod, string label, out DateTime? value,
        out string error)
    {
        value = null;
        error = null;
        if (string.IsNullOrWhiteSpace(text))
        {
            return true;
        }

        if (!DateTime.TryParse(text.Trim(), CultureInfo.CurrentCulture, DateTimeStyles.None, out var parsed))
        {
            error = $"{label} is not a valid date or date and time.";
            return false;
        }

        // A date without a time covers the whole day when used as an upper bound.
        if (endOfPeriod && !text.Contains(':'))
        {
            parsed = parsed.Date.AddDays(1).AddTicks(-1);
        }

        value = parsed;
        return true;
    }

    private async Task SearchAsync()
    {
        if (IsSearching)
        {
            return;
        }

        if (!TryBuildCriteria(out var criteria, out var error))
        {
            ValidationError = error;
            return;
        }

        ValidationError = string.Empty;
        Results.Clear();
        Issues.Clear();
        while (_pending.TryDequeue(out _))
        {
        }

        SelectedResult = null;
        var cancellation = new CancellationTokenSource();
        var completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        _cancellation = cancellation;
        _searchCompletion = completion.Task;
        IsSearching = true;
        StatusMessage = "Searching...";
        var progress = new Progress<AdvancedSearchProgress>(p =>
        {
            if (!IsSearching || cancellation.IsCancellationRequested)
            {
                return;
            }

            Drain();
            StatusMessage = $"Searching... {p.ItemsExamined:N0} items examined, {p.Matches:N0} found";
        });

        AdvancedSearchSummary summary = null;
        try
        {
            summary = await _searchService.SearchAsync(criteria, _pending.Enqueue, progress, cancellation.Token);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            ValidationError = ex.Message;
        }
        finally
        {
            _cancellation = null;
            cancellation.Dispose();
            Drain();
            IsSearching = false;
            if (summary != null)
            {
                Summarize(summary);
            }

            completion.TrySetResult();
        }
    }

    private void Drain()
    {
        lock (_drainLock)
        {
            if (_pending.IsEmpty)
            {
                return;
            }

            var batch = new List<FindFilesResultItem>();
            while (_pending.TryDequeue(out var result))
            {
                batch.Add(new FindFilesResultItem(result));
            }

            // A bulk add resets the grid, which drops its selection; keep what the user selected.
            var selected = SelectedResult;
            Results.AddRange(batch);
            if (selected != null && !ReferenceEquals(SelectedResult, selected))
            {
                SelectedResult = selected;
            }
        }
    }

    private void Summarize(AdvancedSearchSummary summary)
    {
        foreach (var issue in summary.Issues)
        {
            Issues.Add($"[{issue.Severity}] {issue}");
        }

        if (summary.IssuesNotRecorded > 0)
        {
            Issues.Add($"[Warning] {summary.IssuesNotRecorded:N0} further issues were not listed.");
        }

        var parts = new List<string>
        {
            summary.WasCancelled ? "Search stopped." : "Search finished.",
            $"{summary.Matches:N0} found in {summary.ItemsExamined:N0} items examined."
        };
        if (summary.ArchivesSearched > 0)
        {
            parts.Add($"{summary.ArchivesSearched:N0} archives read in place ({summary.ArchiveEntriesExamined:N0} entries, nothing extracted).");
        }

        if (summary.NestedArchivesNotSearched > 0)
        {
            parts.Add($"{summary.NestedArchivesNotSearched:N0} nested archives were not opened.");
        }

        if (summary.ReparsePointsSkipped > 0)
        {
            parts.Add($"{summary.ReparsePointsSkipped:N0} linked folders were not entered.");
        }

        if (summary.ResultLimitReached)
        {
            parts.Add("The result limit was reached; results are incomplete.");
        }

        var problems = summary.Issues.Count(i => i.Severity != AdvancedSearchIssueSeverity.Info) +
                       summary.IssuesNotRecorded;
        if (problems > 0)
        {
            parts.Add($"{problems:N0} problems; see the Issues list - results may be incomplete.");
        }

        StatusMessage = string.Join(" ", parts);
    }

    private async Task BrowseAsync()
    {
        var directory = await _systemDialogService.GetDirectoryAsync(RootDirectory);
        if (!string.IsNullOrWhiteSpace(directory))
        {
            RootDirectory = directory;
        }
    }

    private void OpenSelected()
    {
        var item = SelectedResult;
        if (item == null)
        {
            StatusMessage = "Select a result first.";
            return;
        }

        if (item.Result.IsArchiveEntry)
        {
            StatusMessage = "Entries inside archives are not extracted. Use View (read-only) or Go to archive.";
            return;
        }

        if (!File.Exists(item.FullPath) && !Directory.Exists(item.FullPath))
        {
            StatusMessage = $"'{item.FullPath}' no longer exists.";
            return;
        }

        try
        {
            _resourceOpeningService.Open(item.FullPath);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            StatusMessage = $"Could not open '{item.FullPath}': {ex.Message}";
        }
    }

    private async Task ViewSelectedAsync()
    {
        var item = SelectedResult;
        if (item == null)
        {
            StatusMessage = "Select a result first.";
            return;
        }

        if (item.Result.IsDirectory)
        {
            StatusMessage = "Folders cannot be viewed; use Go to.";
            return;
        }

        if (!item.Result.IsArchiveEntry)
        {
            if (!File.Exists(item.FullPath))
            {
                StatusMessage = $"'{item.FullPath}' no longer exists.";
                return;
            }

            CloseWith(new FindFilesDialogResult
            {
                Action = item.Result.DatabaseTable != null ? FindFilesAction.ViewDatabaseTable : FindFilesAction.ViewFile,
                Path = item.FullPath,
                DatabaseTable = item.Result.DatabaseTable
            });
            return;
        }

        try
        {
            StatusMessage = "Preparing a read-only copy of the single archive entry...";
            var preview = await _searchService.CreateArchiveEntryPreviewAsync(
                item.Result.ContainerPath, item.Result.ArchiveEntryPath, MaximumPreviewBytes);
            CloseWith(new FindFilesDialogResult
            {
                Action = FindFilesAction.ViewFile,
                Path = preview,
                CleanupPreview = () => _searchService.DeletePreview(preview)
            });
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            StatusMessage = $"Cannot view the entry: {ex.Message}";
        }
    }

    private void GoToSelected()
    {
        var item = SelectedResult;
        if (item == null)
        {
            StatusMessage = "Select a result first.";
            return;
        }

        var path = item.Result.LocalPath;
        if (!File.Exists(path) && !Directory.Exists(path))
        {
            StatusMessage = $"'{path}' no longer exists.";
            return;
        }

        // For archive entries only the archive file is located; the pane does not enter it.
        CloseWith(new FindFilesDialogResult {Action = FindFilesAction.GoToPath, Path = path});
    }

    private async Task ShowResultsInPaneAsync()
    {
        if (IsSearching)
        {
            // Panelize what was found so far.
            CancelSearch();
            await _searchCompletion;
        }

        var paths = Results.Select(r => r.Result.LocalPath).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
        if (paths.Length == 0)
        {
            StatusMessage = "There are no results to show.";
            return;
        }

        // Archive entries are represented by their containing archive file.
        CloseWith(new FindFilesDialogResult
        {
            Action = FindFilesAction.ShowResultsInPane,
            Paths = paths,
            SearchRoot = RootDirectory
        });
    }

    private void CloseWith(FindFilesDialogResult result)
    {
        Capture(_parameter?.State);
        CancelSearch();
        Close(result);
    }

    private void Capture(FindFilesState state)
    {
        if (state == null)
        {
            return;
        }

        state.HasValue = true;
        state.RootDirectory = RootDirectory;
        state.NameMasks = NameMasks;
        state.NameCaseSensitive = NameCaseSensitive;
        state.IncludeSubdirectories = IncludeSubdirectories;
        state.IncludeDirectories = IncludeDirectories;
        state.SearchArchives = SearchArchives;
        state.SearchSqliteDatabases = SearchSqliteDatabases;
        state.ContentText = ContentText;
        state.ContentCaseSensitive = ContentCaseSensitive;
        state.ContentEncoding = ContentEncoding;
        state.MinSize = MinSize;
        state.MaxSize = MaxSize;
        state.MinSizeUnit = MinSizeUnit;
        state.MaxSizeUnit = MaxSizeUnit;
        state.DateFrom = DateFrom;
        state.DateTo = DateTo;
        state.DateFieldIndex = DateFieldIndex;
        state.ReadOnly = ReadOnlyFilter;
        state.Hidden = HiddenFilter;
        state.System = SystemFilter;
        state.Archive = ArchiveFilter;
        state.StatusMessage = StatusMessage;
        state.Results.Clear();
        state.Results.AddRange(Results);
        state.Issues.Clear();
        state.Issues.AddRange(Issues);
    }

    private void Restore(FindFilesState state)
    {
        RootDirectory = state.RootDirectory;
        NameMasks = state.NameMasks;
        NameCaseSensitive = state.NameCaseSensitive;
        IncludeSubdirectories = state.IncludeSubdirectories;
        IncludeDirectories = state.IncludeDirectories;
        SearchArchives = state.SearchArchives;
        SearchSqliteDatabases = state.SearchSqliteDatabases;
        ContentText = state.ContentText;
        ContentCaseSensitive = state.ContentCaseSensitive;
        ContentEncoding = state.ContentEncoding;
        MinSize = state.MinSize;
        MaxSize = state.MaxSize;
        MinSizeUnit = state.MinSizeUnit;
        MaxSizeUnit = state.MaxSizeUnit;
        DateFrom = state.DateFrom;
        DateTo = state.DateTo;
        DateFieldIndex = state.DateFieldIndex;
        ReadOnlyFilter = state.ReadOnly;
        HiddenFilter = state.Hidden;
        SystemFilter = state.System;
        ArchiveFilter = state.Archive;
        StatusMessage = state.StatusMessage ?? string.Empty;
        Results.Clear();
        Results.AddRange(state.Results);

        Issues.Clear();
        foreach (var issue in state.Issues)
        {
            Issues.Add(issue);
        }
    }
}
