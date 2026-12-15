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
