using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using RikerCommander.Services.Abstractions.Databases;
using RikerCommander.Services.Abstractions.Models.Databases;
using RikerCommander.ViewModels.Implementations.MainWindow;
using Xunit;

namespace RikerCommander.ViewModels.Tests.FilePanels;

public class SqlitePanelViewModelTests
{
    private static readonly DatabaseObjectInfo People =
        new("people", DatabaseObjectKind.Table, "people", "CREATE TABLE people(id)");
    private static readonly DatabaseObjectInfo Audit =
        new("Audit", DatabaseObjectKind.Table, "Audit", "CREATE TABLE Audit(id)");
    private static readonly DatabaseObjectInfo Adults =
        new("adults", DatabaseObjectKind.View, "adults", "CREATE VIEW adults AS SELECT 1");
    private static readonly DatabaseObjectInfo PeopleIndex =
        new("people_name", DatabaseObjectKind.Index, "people", null);

    [Fact]
    public void ActionsExposeViewAndRefresh()
    {
        var panel = CreatePanel(CreateService().Object);

        Assert.Equal(new[] {"View [F3]", "Refresh [Ctrl+R]"}, panel.Actions.Select(action => action.DisplayLabel));
        Assert.Same(panel.ViewCommand, panel.Actions[0].Command);
        Assert.Same(panel.RefreshCommand, panel.Actions[1].Command);
    }

    [Fact]
    public async Task RootListsObjectFoldersAndEnterNavigatesFoldersOnly()
    {
        var closed = false;
        var panel = CreatePanel(CreateService(People, Audit, Adults, PeopleIndex).Object, () => closed = true);

        await panel.LoadAsync();

        Assert.Equal(new[] {"[..]", "Tables", "Views", "Indexes", "Triggers"}, panel.Entries.Select(e => e.Name));
        Assert.Equal(new[] {"", "2 items", "1 items", "1 items", "0 items"}, panel.Entries.Select(e => e.Details));
        Assert.Equal("db.sqlite", panel.DisplayPath);

        panel.SelectedEntry = panel.Entries[1];
        panel.OpenCommand.Execute(null);
        Assert.Equal(new[] {"[..]", "Audit", "people"}, panel.Entries.Select(e => e.Name));
        Assert.EndsWith("Tables", panel.DisplayPath);

        panel.SelectedEntry = panel.Entries[2];
        panel.OpenCommand.Execute(null);
        Assert.Equal(new[] {"[..]", "Audit", "people"}, panel.Entries.Select(e => e.Name));
        Assert.Contains("F3", panel.StatusMessage);

        panel.ParentCommand.Execute(null);
        Assert.Equal("Tables", panel.SelectedEntry.Name);
        Assert.False(closed);

        panel.SelectedEntry = panel.Entries[3];
        panel.OpenCommand.Execute(null);
        Assert.Equal("on people", panel.Entries[1].Details);
        panel.SelectedEntry = panel.Entries[0];
        panel.OpenCommand.Execute(null);
        Assert.Equal(5, panel.Entries.Count);

        panel.ParentCommand.Execute(null);
        Assert.True(closed);
    }

    [Fact]
    public async Task ViewOpensSelectedObjectAndExplainsWhenNothingViewable()
    {
        var shown = new List<(string Path, DatabaseObjectInfo Object)>();
        var panel = CreatePanel(CreateService(People, Adults).Object, showObject: (path, item) =>
        {
            shown.Add((path, item));
            return Task.CompletedTask;
        });
        await panel.LoadAsync();

        panel.SelectedEntry = panel.Entries[1];
        await panel.ViewSelectedAsync();
        Assert.Empty(shown);
        Assert.Contains("Select a table", panel.StatusMessage);

        panel.OpenCommand.Execute(null);
        panel.SelectedEntry = panel.Entries[1];
        await panel.ViewSelectedAsync();

        Assert.Equal(("db.sqlite", People), Assert.Single(shown));
    }

    [Fact]
    public async Task ViewFailureIsReportedInStatus()
    {
        var panel = CreatePanel(CreateService(People).Object,
            showObject: (_, _) => throw new InvalidOperationException("boom"));
        await panel.LoadAsync();
        panel.SelectedEntry = panel.Entries[1];
        panel.OpenCommand.Execute(null);
        panel.SelectedEntry = panel.Entries[1];

        await panel.ViewSelectedAsync();

        Assert.Equal("View failed: boom", panel.StatusMessage);
    }

    [Fact]
    public async Task LoadFailureIsReportedAndReadOnlyIsExplained()
    {
        var service = new Mock<ISqliteDatabaseService>();
        service.Setup(s => s.ListObjectsAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException("file is not a database"));
        var panel = CreatePanel(service.Object);

        await panel.LoadAsync();

        Assert.False(panel.IsLoading);
        Assert.Empty(panel.Entries);
        Assert.Equal("Unable to open database: file is not a database", panel.StatusMessage);
        panel.ExplainReadOnly();
        Assert.Contains("read-only", panel.StatusMessage);
    }

    [Fact]
    public async Task RefreshKeepsCurrentFolder()
    {
        var service = CreateService(People);
        var panel = CreatePanel(service.Object);
        await panel.LoadAsync();
        panel.SelectedEntry = panel.Entries[1];
        panel.OpenCommand.Execute(null);
        service.Setup(s => s.ListObjectsAsync("db.sqlite", It.IsAny<CancellationToken>()))
            .ReturnsAsync(new[] {People, Audit});

        await panel.LoadAsync();

        Assert.Equal(new[] {"[..]", "Audit", "people"}, panel.Entries.Select(e => e.Name));
    }

    [Fact]
    public async Task CancelBeforeLoadCompletesKeepsPanelEmpty()
    {
        var completion = new TaskCompletionSource<IReadOnlyList<DatabaseObjectInfo>>();
        var service = new Mock<ISqliteDatabaseService>();
        service.Setup(s => s.ListObjectsAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .Returns(completion.Task);
        var panel = CreatePanel(service.Object);

        var loading = panel.LoadAsync();
        Assert.True(panel.IsLoading);
        panel.Cancel();
        completion.SetResult(new[] {People});
        await loading;

        Assert.Empty(panel.Entries);
    }

    private static Mock<ISqliteDatabaseService> CreateService(params DatabaseObjectInfo[] objects)
    {
        var service = new Mock<ISqliteDatabaseService>();
        service.Setup(s => s.ListObjectsAsync("db.sqlite", It.IsAny<CancellationToken>()))
            .ReturnsAsync(objects);
        return service;
    }

    private static SqlitePanelViewModel CreatePanel(ISqliteDatabaseService service, Action close = null,
        Func<string, DatabaseObjectInfo, Task> showObject = null) =>
        new("db.sqlite", service, NullLogger.Instance, close ?? (() => { }), showObject);
}
