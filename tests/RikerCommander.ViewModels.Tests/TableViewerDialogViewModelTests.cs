using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Moq;
using RikerCommander.Services.Abstractions.Databases;
using RikerCommander.Services.Abstractions.Models.Databases;
using RikerCommander.ViewModels.Implementations.Dialogs;
using RikerCommander.ViewModels.Implementations.Dialogs.NavigationParameters;
using Xunit;

namespace RikerCommander.ViewModels.Tests;

public class TableViewerDialogViewModelTests
{
    private static readonly DatabaseObjectInfo People =
        new("people", DatabaseObjectKind.Table, "people", "CREATE TABLE people(id, name)");

    [Fact]
    public async Task LoadsFirstPageAndPagesForwardAndBack()
    {
        var service = new Mock<ISqliteDatabaseService>();
        service.Setup(s => s.ReadPageAsync("a.db", "people", 0, TableViewerDialogViewModel.PageSize,
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(Page(0, true, 2));
        service.Setup(s => s.ReadPageAsync("a.db", "people", 2, TableViewerDialogViewModel.PageSize,
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(Page(2, false, 1));
        var viewModel = new TableViewerDialogViewModel(service.Object);

        await viewModel.ActivateAsync(new TableViewerNavigationParameter("a.db", People));

        Assert.True(viewModel.HasRows);
        Assert.Equal(new[] {"id", "name"}, viewModel.Columns);
        Assert.Equal(2, viewModel.Rows.Count);
        Assert.False(viewModel.HasPreviousPage);
        Assert.True(viewModel.HasNextPage);
        Assert.Equal("Rows 1-2 (more available) - read-only", viewModel.StatusMessage);
        Assert.Equal("a.db - table people", viewModel.Title);
        Assert.Equal(People.Sql, viewModel.Sql);

        viewModel.NextPageCommand.Execute(null);
        Assert.Equal("Rows 3-3 - read-only", viewModel.StatusMessage);
        Assert.True(viewModel.HasPreviousPage);
        Assert.False(viewModel.HasNextPage);

        viewModel.PreviousPageCommand.Execute(null);
        Assert.Equal(2, viewModel.Rows.Count);
        service.Verify(s => s.ReadPageAsync("a.db", "people", 0, TableViewerDialogViewModel.PageSize,
            It.IsAny<CancellationToken>()), Times.Exactly(2));
    }

    [Fact]
    public async Task SortingResetsToFirstPageTogglesAndPersistsAcrossNavigationAndReload()
    {
        var service = new Mock<ISqliteDatabaseService>();
        service.Setup(s => s.ReadPageAsync("a.db", "people", It.IsAny<long>(), It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Page(0, true, 200));
        var requests = new List<(long Offset, DatabaseTableSort Sort)>();
        service.Setup(s => s.ReadPageAsync("a.db", "people", It.IsAny<long>(), It.IsAny<int>(),
                It.IsAny<DatabaseTableSort>(), It.IsAny<CancellationToken>()))
            .Returns((string _, string _, long offset, int _, DatabaseTableSort sort, CancellationToken _) =>
            {
                requests.Add((offset, sort));
                return Task.FromResult(Page(offset, true, 200));
            });
        var viewModel = new TableViewerDialogViewModel(service.Object);
        await viewModel.ActivateAsync(new TableViewerNavigationParameter("a.db", People));
        Assert.Null(viewModel.SortColumnIndex);

        await viewModel.SortAsync(1);
        Assert.Equal(1, viewModel.SortColumnIndex);
        Assert.False(viewModel.IsSortDescending);
        Assert.False(viewModel.HasPreviousPage);
        viewModel.NextPageCommand.Execute(null);
        Assert.True(viewModel.HasPreviousPage);
        viewModel.ReloadCommand.Execute(null);
        viewModel.PreviousPageCommand.Execute(null);
        viewModel.NextPageCommand.Execute(null);
        await viewModel.SortAsync(1);
        Assert.True(viewModel.IsSortDescending);
        Assert.False(viewModel.HasPreviousPage);
        await viewModel.SortAsync(0);
        Assert.Equal(0, viewModel.SortColumnIndex);
        Assert.False(viewModel.IsSortDescending);
        Assert.Equal(new[]
        {
            (0L, new DatabaseTableSort(1)), (200L, new DatabaseTableSort(1)),
            (200L, new DatabaseTableSort(1)), (0L, new DatabaseTableSort(1)),
            (200L, new DatabaseTableSort(1)), (0L, new DatabaseTableSort(1, true)),
            (0L, new DatabaseTableSort(0))
        }, requests);
    }

    [Fact]
    public async Task FailedSortKeepsThePreviousRowsAndSortIndicator()
    {
        var service = new Mock<ISqliteDatabaseService>();
        service.Setup(s => s.ReadPageAsync("a.db", "people", 0, It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Page(0, true, 2));
        service.Setup(s => s.ReadPageAsync("a.db", "people", 0, It.IsAny<int>(),
                new DatabaseTableSort(1), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Page(0, true, 1));
        service.Setup(s => s.ReadPageAsync("a.db", "people", 0, It.IsAny<int>(),
                new DatabaseTableSort(1, true), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException("database is locked"));
        var viewModel = new TableViewerDialogViewModel(service.Object);
        await viewModel.ActivateAsync(new TableViewerNavigationParameter("a.db", People));
        await viewModel.SortAsync(1);
        var rows = viewModel.Rows;

        await viewModel.SortAsync(1);

        Assert.Equal("Unable to read rows: database is locked", viewModel.StatusMessage);
        Assert.Equal(1, viewModel.SortColumnIndex);
        Assert.False(viewModel.IsSortDescending);
        Assert.Same(rows, viewModel.Rows);
        Assert.False(viewModel.IsBusy);
    }

    [Fact]
    public async Task SupersededSortCannotReplaceNewerRowsOrStatus()
    {
        var service = new Mock<ISqliteDatabaseService>();
        service.Setup(s => s.ReadPageAsync("a.db", "people", 0, It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Page(0, true, 2));
        var pending = new TaskCompletionSource<DatabaseTablePage>();
        CancellationToken firstToken = default;
        service.Setup(s => s.ReadPageAsync("a.db", "people", 0, It.IsAny<int>(),
                new DatabaseTableSort(1), It.IsAny<CancellationToken>()))
            .Returns((string _, string _, long _, int _, DatabaseTableSort _, CancellationToken token) =>
            {
                firstToken = token;
                return pending.Task;
            });
        service.Setup(s => s.ReadPageAsync("a.db", "people", 0, It.IsAny<int>(),
                new DatabaseTableSort(0), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Page(0, false, 1));
        var viewModel = new TableViewerDialogViewModel(service.Object);
        await viewModel.ActivateAsync(new TableViewerNavigationParameter("a.db", People));
        var firstSort = viewModel.SortAsync(1);
        await viewModel.SortAsync(0);
        Assert.True(firstToken.IsCancellationRequested);
        pending.SetResult(Page(0, true, 2));
        await firstSort;

        Assert.Equal(0, viewModel.SortColumnIndex);
        Assert.Single(viewModel.Rows);
        Assert.Equal("Rows 1-1 - read-only", viewModel.StatusMessage);
        Assert.False(viewModel.IsBusy);
    }

    [Fact]
    public async Task IndexesShowSqlWithoutReadingRows()
    {
        var service = new Mock<ISqliteDatabaseService>(MockBehavior.Strict);
        var viewModel = new TableViewerDialogViewModel(service.Object);

        await viewModel.ActivateAsync(new TableViewerNavigationParameter("a.db",
            new DatabaseObjectInfo("auto", DatabaseObjectKind.Index, "people", null)));

        Assert.False(viewModel.HasRows);
        Assert.Contains("automatic index", viewModel.Sql);
        Assert.Contains("no rows", viewModel.StatusMessage);
    }

    [Fact]
    public async Task ReadErrorsAreShownInStatus()
    {
        var service = new Mock<ISqliteDatabaseService>();
        service.Setup(s => s.ReadPageAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<long>(),
                It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException("no such module: fts5"));
        var viewModel = new TableViewerDialogViewModel(service.Object);

        await viewModel.ActivateAsync(new TableViewerNavigationParameter("a.db", People));

        Assert.False(viewModel.IsBusy);
        Assert.Equal("Unable to read rows: no such module: fts5", viewModel.StatusMessage);
    }

    [Fact]
    public async Task ActivationRequiresObject() =>
        await Assert.ThrowsAsync<ArgumentException>(() =>
            new TableViewerDialogViewModel(new Mock<ISqliteDatabaseService>().Object)
                .ActivateAsync(new TableViewerNavigationParameter("a.db", null)));

    private static DatabaseTablePage Page(long offset, bool hasMore, int count)
    {
        var rows = new List<IReadOnlyList<string>>();
        for (var index = 0; index < count; index++)
        {
            rows.Add(new[] {(offset + index + 1).ToString(), "n"});
        }
        return new DatabaseTablePage(new[] {"id", "name"}, rows, offset, hasMore);
    }
}
