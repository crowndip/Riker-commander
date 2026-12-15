using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Input;
using ReactiveUI.Reactive;
using RikerCommander.Services.Abstractions.Databases;
using RikerCommander.Services.Abstractions.Models.Databases;
using RikerCommander.ViewModels.Implementations.Dialogs.NavigationParameters;
using RikerCommander.ViewModels.Services;

namespace RikerCommander.ViewModels.Implementations.Dialogs;

public sealed class TableViewerDialogViewModel :
    ParameterizedDialogViewModelBaseAsync<DialogResultBase, TableViewerNavigationParameter>, IDisposable
{
    public const int PageSize = 200;

    private readonly ISqliteDatabaseService _databaseService;
    private CancellationTokenSource _cancellation;
    private DatabaseTablePage _page;
    private DatabaseTableSort _sort;
    private IReadOnlyList<string> _columns = Array.Empty<string>();
    private IReadOnlyList<IReadOnlyList<string>> _rows = Array.Empty<IReadOnlyList<string>>();
    private string _statusMessage = string.Empty;
    private bool _isBusy;

    public TableViewerDialogViewModel(ISqliteDatabaseService databaseService)
    {
        _databaseService = databaseService;
        PreviousPageCommand = ReactiveCommand.CreateFromTask(PreviousPageAsync);
        NextPageCommand = ReactiveCommand.CreateFromTask(NextPageAsync);
        ReloadCommand = ReactiveCommand.CreateFromTask(() => LoadPageAsync(_page?.Offset ?? 0));
        CancelCommand = ReactiveCommand.Create(Cancel);
    }

    public ICommand PreviousPageCommand { get; }

    public ICommand NextPageCommand { get; }

    public ICommand ReloadCommand { get; }

    public ICommand CancelCommand { get; }

    public string DatabasePath { get; private set; } = string.Empty;

    public DatabaseObjectInfo DatabaseObject { get; private set; }

    public string Title => DatabaseObject is null
        ? Path.GetFileName(DatabasePath)
        : $"{Path.GetFileName(DatabasePath)} - {DatabaseObject.Kind.ToString().ToLowerInvariant()} {DatabaseObject.Name}";

    public bool HasRows => DatabaseObject?.Kind is DatabaseObjectKind.Table or DatabaseObjectKind.View;

    public string Sql => DatabaseObject?.Sql ?? "(automatic index - no SQL definition)";

    /// <summary>Column headers of the current page; rows are aligned by index.</summary>
    public IReadOnlyList<string> Columns
    {
        get => _columns;
        private set => this.RaiseAndSetIfChanged(ref _columns, value);
    }

    public IReadOnlyList<IReadOnlyList<string>> Rows
    {
        get => _rows;
        private set => this.RaiseAndSetIfChanged(ref _rows, value);
    }

    public string StatusMessage
    {
        get => _statusMessage;
        private set => this.RaiseAndSetIfChanged(ref _statusMessage, value);
    }

    public bool IsBusy
    {
        get => _isBusy;
        private set => this.RaiseAndSetIfChanged(ref _isBusy, value);
    }

    public bool HasPreviousPage => _page is { Offset: > 0 };

    public bool HasNextPage => _page is { HasMore: true };

    public int? SortColumnIndex => _sort?.ColumnIndex;

    public bool IsSortDescending => _sort?.Descending == true;

    public Task SortAsync(int columnIndex)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(columnIndex);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(columnIndex, Columns.Count);
        var sort = new DatabaseTableSort(columnIndex, SortColumnIndex == columnIndex && !IsSortDescending);
        return LoadPageAsync(0, sort: sort);
    }

    public override async Task ActivateAsync(TableViewerNavigationParameter parameter,
        CancellationToken cancellationToken = default)
    {
        if (parameter is null || string.IsNullOrWhiteSpace(parameter.DatabasePath) ||
            parameter.DatabaseObject is null)
        {
            throw new ArgumentException("A database object must be selected for viewing.", nameof(parameter));
        }

        DatabasePath = parameter.DatabasePath;
        DatabaseObject = parameter.DatabaseObject;
        this.RaisePropertyChanged(nameof(DatabasePath));
        this.RaisePropertyChanged(nameof(DatabaseObject));
        this.RaisePropertyChanged(nameof(Title));
        this.RaisePropertyChanged(nameof(HasRows));
        this.RaisePropertyChanged(nameof(Sql));
        if (HasRows)
        {
            await LoadPageAsync(0, cancellationToken);
        }
        else
        {
            StatusMessage = $"{DatabaseObject.Kind}s have no rows; see the SQL definition.";
        }
    }

    private Task PreviousPageAsync() =>
        HasPreviousPage ? LoadPageAsync(Math.Max(0, _page.Offset - PageSize)) : Task.CompletedTask;

    private Task NextPageAsync() =>
        HasNextPage ? LoadPageAsync(_page.Offset + _page.Rows.Count) : Task.CompletedTask;

    private async Task LoadPageAsync(long offset, CancellationToken externalCancellation = default,
        DatabaseTableSort sort = null)
    {
        if (!HasRows)
        {
            return;
        }

        sort ??= _sort;
        Cancel();
        var cancellation = CancellationTokenSource.CreateLinkedTokenSource(externalCancellation);
        _cancellation = cancellation;
        IsBusy = true;
        StatusMessage = "Reading rows...";
        try
        {
            var page = sort is null
                ? await _databaseService.ReadPageAsync(DatabasePath, DatabaseObject.Name, offset, PageSize, cancellation.Token)
                : await _databaseService.ReadPageAsync(DatabasePath, DatabaseObject.Name, offset, PageSize, sort, cancellation.Token);
            cancellation.Token.ThrowIfCancellationRequested();
            if (!ReferenceEquals(_cancellation, cancellation))
            {
                return;
            }
            _page = page;
            _sort = sort;
            Columns = page.Columns;
            Rows = page.Rows;
            this.RaisePropertyChanged(nameof(SortColumnIndex));
            this.RaisePropertyChanged(nameof(IsSortDescending));
            this.RaisePropertyChanged(nameof(HasPreviousPage));
            this.RaisePropertyChanged(nameof(HasNextPage));
            StatusMessage = page.Rows.Count == 0
                ? offset == 0 ? "No rows - read-only" : "No more rows - read-only"
                : $"Rows {page.Offset + 1:N0}-{page.Offset + page.Rows.Count:N0}" +
                  (page.HasMore ? " (more available)" : string.Empty) + " - read-only";
        }
        catch (OperationCanceledException) when (!externalCancellation.IsCancellationRequested)
        {
            if (ReferenceEquals(_cancellation, cancellation))
            {
                StatusMessage = "Loading cancelled.";
            }
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            if (ReferenceEquals(_cancellation, cancellation))
            {
                StatusMessage = $"Unable to read rows: {exception.Message}";
            }
        }
        finally
        {
            if (ReferenceEquals(_cancellation, cancellation))
            {
                _cancellation = null;
                IsBusy = false;
            }
            cancellation.Dispose();
        }
    }

    private void Cancel() => _cancellation?.Cancel();

    public void Dispose()
    {
        Cancel();
    }
}
