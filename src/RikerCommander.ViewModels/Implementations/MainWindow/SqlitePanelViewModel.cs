using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Input;
using Avalonia.Input;
using Microsoft.Extensions.Logging;
using ReactiveUI.Reactive;
using RikerCommander.Services.Abstractions.Databases;
using RikerCommander.Services.Abstractions.Models.Databases;
using RikerCommander.ViewModels.Interfaces.MainWindow.FilePanels;

namespace RikerCommander.ViewModels.Implementations.MainWindow;

/// <summary>
/// Read-only browser for a SQLite database: the root lists object folders (Tables, Views, ...),
/// each folder lists its objects and View (F3) opens the selected object.
/// </summary>
public sealed class SqlitePanelViewModel : ViewModelBase, IVirtualPanelViewModel
{
    private static readonly (DatabaseObjectKind Kind, string Folder)[] Folders =
    {
        (DatabaseObjectKind.Table, "Tables"),
        (DatabaseObjectKind.View, "Views"),
        (DatabaseObjectKind.Index, "Indexes"),
        (DatabaseObjectKind.Trigger, "Triggers")
    };

    private readonly ISqliteDatabaseService _databaseService;
    private readonly ILogger _logger;
    private readonly Action _close;
    private readonly Func<string, DatabaseObjectInfo, Task> _showObject;
    private IReadOnlyList<DatabaseObjectInfo> _objects = Array.Empty<DatabaseObjectInfo>();
    private CancellationTokenSource _loadingCancellation;
    private DatabaseObjectKind? _folder;
    private string _statusMessage;
    private bool _isLoading;
    private bool _closed;
    private SqlitePanelEntry _selectedEntry;

    public SqlitePanelViewModel(string databasePath, ISqliteDatabaseService databaseService, ILogger logger,
        Action close, Func<string, DatabaseObjectInfo, Task> showObject)
    {
        DatabasePath = databasePath;
        _databaseService = databaseService;
        _logger = logger;
        _close = close;
        _showObject = showObject;
        OpenCommand = ReactiveCommand.Create(OpenSelected);
        ParentCommand = ReactiveCommand.Create(GoToParent);
        CloseCommand = ReactiveCommand.Create(close);
        RefreshCommand = ReactiveCommand.CreateFromTask(LoadAsync);
        ViewCommand = ReactiveCommand.CreateFromTask(ViewSelectedAsync);
        Actions = Array.AsReadOnly(new[]
        {
            new VirtualPanelAction("View", ViewCommand, new KeyGesture(Key.F3)),
            new VirtualPanelAction("Refresh", RefreshCommand, new KeyGesture(Key.R, KeyModifiers.Control))
        });
    }

    public string DatabasePath { get; }

    public string DisplayPath => _folder is null
        ? DatabasePath
        : DatabasePath + Path.DirectorySeparatorChar + GetFolderName(_folder.Value);

    public ObservableCollection<SqlitePanelEntry> Entries { get; } = new();

    public SqlitePanelEntry SelectedEntry
    {
        get => _selectedEntry;
        set => this.RaiseAndSetIfChanged(ref _selectedEntry, value);
    }

    public string StatusMessage
    {
        get => _statusMessage;
        private set => this.RaiseAndSetIfChanged(ref _statusMessage, value);
    }

    public bool IsLoading
    {
        get => _isLoading;
        private set => this.RaiseAndSetIfChanged(ref _isLoading, value);
    }

    public ICommand OpenCommand { get; }
    public ICommand ParentCommand { get; }
    public ICommand CloseCommand { get; }
    public ICommand RefreshCommand { get; }
    public ICommand ViewCommand { get; }
    public IReadOnlyList<VirtualPanelAction> Actions { get; }

    public async Task LoadAsync()
    {
        _loadingCancellation?.Cancel();
        using var cancellation = new CancellationTokenSource();
        _loadingCancellation = cancellation;
        IsLoading = true;
        _objects = Array.Empty<DatabaseObjectInfo>();
        SelectedEntry = null;
        Entries.Clear();
        StatusMessage = "Reading database...";
        try
        {
            var objects = await _databaseService.ListObjectsAsync(DatabasePath, cancellation.Token);
            cancellation.Token.ThrowIfCancellationRequested();
            if (_closed)
            {
                return;
            }
            _objects = objects;
            ShowFolder(_folder);
        }
        catch (OperationCanceledException) when (cancellation.IsCancellationRequested)
        {
        }
        catch (Exception exception) when (exception is not OutOfMemoryException and not StackOverflowException and
                                          not AccessViolationException)
        {
            _logger.LogError(exception, "Unable to browse database {DatabasePath}", DatabasePath);
            if (ReferenceEquals(_loadingCancellation, cancellation) && !_closed)
            {
                StatusMessage = $"Unable to open database: {exception.Message}";
            }
        }
        finally
        {
            if (ReferenceEquals(_loadingCancellation, cancellation))
            {
                _loadingCancellation = null;
                IsLoading = false;
            }
        }
    }

    public void Cancel()
    {
        _closed = true;
        _loadingCancellation?.Cancel();
    }

    public void ExplainReadOnly() =>
        StatusMessage = "The database is opened read-only. Use View (F3) to see the contents of a table or view.";

    private void OpenSelected()
    {
        if (IsLoading || SelectedEntry is null)
        {
            return;
        }
        if (SelectedEntry.IsParent)
        {
            GoToParent();
        }
        else if (SelectedEntry.IsFolder)
        {
            ShowFolder(SelectedEntry.Kind);
        }
        else
        {
            StatusMessage = $"Press View (F3) to see the contents of '{SelectedEntry.Name}'.";
        }
    }

    private void GoToParent()
    {
        if (_folder is null)
        {
            _close();
            return;
        }
        if (!IsLoading)
        {
            var previous = _folder.Value;
            ShowFolder(null);
            SelectedEntry = Entries.FirstOrDefault(entry => entry.IsFolder && !entry.IsParent && entry.Kind == previous);
        }
    }

    private void ShowFolder(DatabaseObjectKind? folder)
    {
        _folder = folder;
        this.RaisePropertyChanged(nameof(DisplayPath));
        SelectedEntry = null;
        Entries.Clear();
        Entries.Add(SqlitePanelEntry.Parent);
        if (folder is null)
        {
            foreach (var (kind, name) in Folders)
            {
                var count = _objects.Count(item => item.Kind == kind);
                Entries.Add(new SqlitePanelEntry(name, kind, true, false, $"{count:N0} items", null));
            }
            StatusMessage = $"{_objects.Count:N0} objects - read-only database";
            return;
        }

        var children = _objects.Where(item => item.Kind == folder.Value)
            .OrderBy(item => item.Name, StringComparer.OrdinalIgnoreCase)
            .ThenBy(item => item.Name, StringComparer.Ordinal)
            .ToList();
        foreach (var item in children)
        {
            var details = item.Kind is DatabaseObjectKind.Index or DatabaseObjectKind.Trigger
                ? $"on {item.TableName}"
                : item.Kind.ToString().ToUpperInvariant();
            Entries.Add(new SqlitePanelEntry(item.Name, item.Kind, false, false, details, item));
        }
        StatusMessage = $"{children.Count:N0} {GetFolderName(folder.Value).ToLowerInvariant()} - read-only database";
    }

    public async Task ViewSelectedAsync()
    {
        if (IsLoading)
        {
            return;
        }
        var selected = SelectedEntry;
        if (selected?.DatabaseObject is null)
        {
            StatusMessage = "Select a table, view, index or trigger to view.";
            return;
        }
        if (_showObject is null)
        {
            return;
        }
        try
        {
            await _showObject(DatabasePath, selected.DatabaseObject);
        }
        catch (Exception exception) when (exception is not OutOfMemoryException and not StackOverflowException and
                                          not AccessViolationException)
        {
            _logger.LogError(exception, "Unable to view {Object} from database {DatabasePath}",
                selected.Name, DatabasePath);
            StatusMessage = $"View failed: {exception.Message}";
        }
    }

    private static string GetFolderName(DatabaseObjectKind kind) => Folders.First(folder => folder.Kind == kind).Folder;
}

public sealed record SqlitePanelEntry(
    string Name,
    DatabaseObjectKind Kind,
    bool IsFolder,
    bool IsParent,
    string Details,
    DatabaseObjectInfo DatabaseObject)
{
    public static SqlitePanelEntry Parent { get; } =
        new("[..]", DatabaseObjectKind.Table, true, true, string.Empty, null);
}
