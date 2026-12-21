using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reactive;
using System.Reactive.Threading.Tasks;
using System.Threading;
using System.Threading.Tasks;
using Moq;
using ReactiveUI.Reactive;
using RikerCommander.Services.Abstractions;
using RikerCommander.Services.Abstractions.AdvancedSearch;
using RikerCommander.Services.Abstractions.Models.Databases;
using RikerCommander.ViewModels.Implementations.Dialogs;
using RikerCommander.ViewModels.Implementations.Dialogs.NavigationParameters;
using RikerCommander.ViewModels.Implementations.Dialogs.Results;
using RikerCommander.ViewModels.Interfaces.MainWindow.FilePanels;
using RikerCommander.ViewModels.Services;
using RikerCommander.ViewModels.Services.Implementations;
using RikerCommander.ViewModels.Services.Interfaces;
using Xunit;

namespace RikerCommander.ViewModels.Tests;

public class FindFilesDialogTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "riker-find-" + Guid.NewGuid().ToString("N"));
    private readonly Mock<IAdvancedSearchService> _search = new();
    private readonly Mock<IResourceOpeningService> _opening = new();
    private readonly Mock<ISystemDialogService> _system = new();
    private readonly FindFilesDialogViewModel _dialog;
    private FindFilesDialogResult _closedWith;
    private AdvancedSearchCriteria _criteria;

    public FindFilesDialogTests()
    {
        Directory.CreateDirectory(_root);
        _dialog = new FindFilesDialogViewModel(_search.Object, _opening.Object, _system.Object);
        _dialog.CloseRequested += (_, args) => _closedWith = args.Result;
        _dialog.Activate(new FindFilesNavigationParameter(_root));
    }

    public void Dispose() => Directory.Delete(_root, true);

    private static AdvancedSearchResult LocalHit(string path) =>
        new(path, Path.GetDirectoryName(path), Path.GetFileName(path), null, false, 1234567, DateTime.Now,
            FileAttributes.Archive | FileAttributes.ReadOnly, "line 3: x");

    private static AdvancedSearchResult ArchiveHit(string archive) =>
        new(archive + "!/in/a.txt", archive, "a.txt", "in/a.txt", false, 5, null, null, "line 1: y");

    private void SetupSearch(params AdvancedSearchResult[] hits) =>
        _search.Setup(s => s.SearchAsync(It.IsAny<AdvancedSearchCriteria>(), It.IsAny<Action<AdvancedSearchResult>>(),
                It.IsAny<IProgress<AdvancedSearchProgress>>(), It.IsAny<CancellationToken>()))
            .Returns((AdvancedSearchCriteria c, Action<AdvancedSearchResult> sink, IProgress<AdvancedSearchProgress> _,
                CancellationToken _) =>
            {
                _criteria = c;
                foreach (var hit in hits)
                {
                    sink(hit);
                }

                var summary = new AdvancedSearchSummary {Matches = hits.Length, ItemsExamined = 10};
                summary.Issues.Add(new AdvancedSearchIssue(AdvancedSearchIssueSeverity.Warning, "p", "was skipped"));
                return Task.FromResult(summary);
            });

    private static Task Execute(System.Windows.Input.ICommand command) =>
        Assert.IsType<ReactiveCommand<Unit, Unit>>(command).Execute().ToTask();

    [Fact]
    public void ActivationUsesStartDirectory() => Assert.Equal(_root, _dialog.RootDirectory);

    [Fact]
    public async Task SearchBuildsCriteriaFromEveryFilter()
    {
        SetupSearch(LocalHit(Path.Combine(_root, "a.txt")));
        _dialog.NameMasks = "*.txt|b*";
        _dialog.ContentText = "needle";
        _dialog.ContentCaseSensitive = true;
        _dialog.ContentEncoding = AdvancedSearchTextEncoding.Windows1252;
        _dialog.MinSize = "1";
        _dialog.MinSizeUnit = SizeUnit.KiB;
        _dialog.MaxSize = "2";
        _dialog.MaxSizeUnit = SizeUnit.MiB;
        _dialog.DateFrom = "2024-01-02";
        _dialog.DateTo = "2024-01-03";
        _dialog.DateFieldIndex = 1;
        _dialog.ReadOnlyFilter = AttributeChoice.Set;
        _dialog.HiddenFilter = AttributeChoice.NotSet;
        _dialog.SearchArchives = true;
        _dialog.SearchSqliteDatabases = true;

        await Execute(_dialog.SearchCommand);

        Assert.True(_criteria.SearchSqliteDatabases);
        Assert.Equal(1024, _criteria.MinSizeBytes);
        Assert.Equal(2 * 1024 * 1024, _criteria.MaxSizeBytes);
        Assert.Equal(AdvancedSearchDateField.Created, _criteria.DateField);
        Assert.Equal(new DateTime(2024, 1, 2), _criteria.DateFrom);
        Assert.Equal(new DateTime(2024, 1, 4).AddTicks(-1), _criteria.DateTo);
        Assert.Equal(FileAttributes.ReadOnly, _criteria.RequiredAttributes);
        Assert.Equal(FileAttributes.Hidden, _criteria.ExcludedAttributes);
        Assert.True(_criteria.SearchArchives);
        Assert.True(_criteria.ContentCaseSensitive);
        Assert.Equal(AdvancedSearchTextEncoding.Windows1252, _criteria.ContentEncoding);
        Assert.Equal("*.txt|b*", _criteria.NameMasks);
    }

    [Fact]
    public async Task ResultsShowPathContainerExactSizeAndIssuesAreListed()
    {
        var file = Path.Combine(_root, "a.txt");
        var archive = Path.Combine(_root, "p.zip");
        SetupSearch(LocalHit(file), ArchiveHit(archive));

        await Execute(_dialog.SearchCommand);

        Assert.Equal(2, _dialog.Results.Count);
        var local = _dialog.Results[0];
        Assert.Equal(file, local.FullPath);
        Assert.Equal(_root, local.Container);
        Assert.Contains("1", local.SizeText);
        Assert.EndsWith(" B", local.SizeText);
        Assert.Equal("File", local.Kind);
        Assert.Equal("R--A", local.AttributesText);
        var entry = _dialog.Results[1];
        Assert.Equal("Archive entry", entry.Kind);
        Assert.Equal(archive + "!/in/a.txt", entry.FullPath);
        Assert.Equal("n/a", entry.AttributesText);
        Assert.Contains("2", _dialog.StatusMessage);
        Assert.Contains(_dialog.Issues, i => i.Contains("was skipped"));
        Assert.Contains("problems", _dialog.StatusMessage);
    }

    [Theory]
    [InlineData("abc", "", "", "Minimum size")]
    [InlineData("", "-1", "", "Maximum size")]
    [InlineData("", "", "notadate", "date")]
    public async Task InvalidInputShowsValidationErrorAndDoesNotSearch(string min, string max, string date, string text)
    {
        SetupSearch();
        _dialog.MinSize = min;
        _dialog.MaxSize = max;
        _dialog.DateFrom = date;

        await Execute(_dialog.SearchCommand);

        Assert.Contains(text, _dialog.ValidationError);
        _search.Verify(s => s.SearchAsync(It.IsAny<AdvancedSearchCriteria>(), It.IsAny<Action<AdvancedSearchResult>>(),
            It.IsAny<IProgress<AdvancedSearchProgress>>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public void MissingDirectoryAndBadMasksAreRejected()
    {
        _dialog.RootDirectory = Path.Combine(_root, "missing");
        Assert.False(_dialog.TryBuildCriteria(out _, out var error));
        Assert.Contains("does not exist", error);

        _dialog.RootDirectory = _root;
        _dialog.NameMasks = "a|b|c";
        Assert.False(_dialog.TryBuildCriteria(out _, out error));
        Assert.Contains("|", error);
    }

    [Fact]
    public async Task OpenLocalFileUsesShellButArchiveEntryIsNeverExtracted()
    {
        var file = Path.Combine(_root, "a.txt");
        File.WriteAllText(file, "x");
        var archive = Path.Combine(_root, "p.zip");
        SetupSearch(LocalHit(file), ArchiveHit(archive));
        await Execute(_dialog.SearchCommand);

        _dialog.SelectedResult = _dialog.Results[0];
        await Execute(_dialog.OpenCommand);
        _dialog.SelectedResult = _dialog.Results[1];
        await Execute(_dialog.OpenCommand);

        _opening.Verify(o => o.Open(file), Times.Once);
        _opening.Verify(o => o.Open(It.IsAny<string>()), Times.Once);
        Assert.Contains("not extracted", _dialog.StatusMessage);
    }

    [Fact]
    public async Task ViewArchiveEntryCreatesPreviewAndReturnsCleanup()
    {
        var archive = Path.Combine(_root, "p.zip");
        File.WriteAllText(archive, "zip");
        SetupSearch(ArchiveHit(archive));
        _search.Setup(s => s.CreateArchiveEntryPreviewAsync(archive, "in/a.txt",
                FindFilesDialogViewModel.MaximumPreviewBytes, It.IsAny<CancellationToken>()))
            .ReturnsAsync("preview.txt");
        await Execute(_dialog.SearchCommand);
        _dialog.SelectedResult = _dialog.Results[0];

        await Execute(_dialog.ViewCommand);

        Assert.Equal(FindFilesAction.ViewFile, _closedWith.Action);
        Assert.Equal("preview.txt", _closedWith.Path);
        _closedWith.CleanupPreview();
        _search.Verify(s => s.DeletePreview("preview.txt"), Times.Once);
    }

    [Fact]
    public async Task GoToArchiveEntryTargetsContainingArchiveAndShowResultsDeduplicates()
    {
        var archive = Path.Combine(_root, "p.zip");
        File.WriteAllText(archive, "zip");
        SetupSearch(ArchiveHit(archive), ArchiveHit(archive));
        await Execute(_dialog.SearchCommand);

        _dialog.SelectedResult = _dialog.Results[0];
        await Execute(_dialog.GoToCommand);
        Assert.Equal(FindFilesAction.GoToPath, _closedWith.Action);
        Assert.Equal(archive, _closedWith.Path);

        await Execute(_dialog.ShowInPaneCommand);
        Assert.Equal(FindFilesAction.ShowResultsInPane, _closedWith.Action);
        Assert.Equal(archive, Assert.Single(_closedWith.Paths));
        Assert.Equal(_root, _closedWith.SearchRoot);
    }

    [Fact]
    public async Task PanelizeDuringSearchStopsItAndPanelizesResultsFoundSoFar()
    {
        var file = Path.Combine(_root, "a.txt");
        var started = new TaskCompletionSource();
        _search.Setup(s => s.SearchAsync(It.IsAny<AdvancedSearchCriteria>(), It.IsAny<Action<AdvancedSearchResult>>(),
                It.IsAny<IProgress<AdvancedSearchProgress>>(), It.IsAny<CancellationToken>()))
            .Returns(async (AdvancedSearchCriteria _, Action<AdvancedSearchResult> sink,
                IProgress<AdvancedSearchProgress> _, CancellationToken token) =>
            {
                sink(LocalHit(file));
                started.SetResult();
                await Task.Delay(Timeout.Infinite, token).ContinueWith(_ => { });
                return new AdvancedSearchSummary {Matches = 1, WasCancelled = true};
            });

        _dialog.SearchCommand.Execute(null);
        await started.Task;
        Assert.True(_dialog.IsSearching);

        await Execute(_dialog.ShowInPaneCommand);

        Assert.False(_dialog.IsSearching);
        Assert.Equal(FindFilesAction.ShowResultsInPane, _closedWith.Action);
        Assert.Equal(file, Assert.Single(_closedWith.Paths));
    }

    [Fact]
    public async Task LargeResultBatchesRaiseASingleResetNotification()
    {
        var hits = Enumerable.Range(0, 500).Select(i => LocalHit(Path.Combine(_root, $"f{i}.txt"))).ToArray();
        SetupSearch(hits);
        await Execute(_dialog.SearchCommand);
        Assert.Equal(500, _dialog.Results.Count);
        var resets = 0;
        var adds = 0;
        _dialog.Results.CollectionChanged += (_, e) =>
        {
            if (e.Action == System.Collections.Specialized.NotifyCollectionChangedAction.Reset)
            {
                resets++;
            }
            else if (e.Action == System.Collections.Specialized.NotifyCollectionChangedAction.Add)
            {
                adds++;
            }
        };

        _dialog.Results.AddRange(_dialog.Results.ToList());

        Assert.Equal(1000, _dialog.Results.Count);
        Assert.Equal(1, resets);
        Assert.Equal(0, adds);
    }

    [Fact]
    public async Task StateIsRestoredWhenDialogIsReopenedAfterViewing()
    {
        var file = Path.Combine(_root, "a.txt");
        File.WriteAllText(file, "x");
        SetupSearch(LocalHit(file));
        _dialog.ContentText = "needle";
        _dialog.NameMasks = "*.txt";
        await Execute(_dialog.SearchCommand);
        _dialog.SelectedResult = _dialog.Results[0];
        var state = new FindFilesState();
        var first = new FindFilesDialogViewModel(_search.Object, _opening.Object, _system.Object);
        first.Activate(new FindFilesNavigationParameter(_root, state));
        first.ContentText = "needle";
        first.ContentEncoding = AdvancedSearchTextEncoding.Windows1252;
        first.SearchSqliteDatabases = true;
        await Execute(first.SearchCommand);
        first.SelectedResult = first.Results[0];
        await Execute(first.ViewCommand);

        var second = new FindFilesDialogViewModel(_search.Object, _opening.Object, _system.Object);
        second.Activate(new FindFilesNavigationParameter(_root, state));

        Assert.Equal("needle", second.ContentText);
        Assert.Equal(AdvancedSearchTextEncoding.Windows1252, second.ContentEncoding);
        Assert.True(second.SearchSqliteDatabases);
        Assert.Single(second.Results);
    }

    [Fact]
    public async Task SqliteMatchesShowTablesViewReadOnlyAndPanelizeOnlyTheDatabase()
    {
        var database = Path.Combine(_root, "sample.db");
        File.WriteAllText(database, "database fixture");
        var people = new DatabaseObjectInfo("people", DatabaseObjectKind.Table, "people", "CREATE TABLE people(name)");
        var orders = new DatabaseObjectInfo("orders", DatabaseObjectKind.Table, "orders", "CREATE TABLE orders(note)");
        SetupSearch(
            new AdvancedSearchResult(database, _root, "sample.db", null, false, 200, null, FileAttributes.Normal,
                "name: needle", people),
            new AdvancedSearchResult(database, _root, "sample.db", null, false, 200, null, FileAttributes.Normal,
                "note: needle", orders));
        await Execute(_dialog.SearchCommand);

        var item = _dialog.Results[0];
        Assert.Equal(database, item.FullPath);
        Assert.Equal("SQLite table", item.Kind);
        Assert.Equal("people", item.Table);
        Assert.Equal("name: needle", item.Match);
        _dialog.SelectedResult = item;
        await Execute(_dialog.ViewCommand);
        Assert.Equal(FindFilesAction.ViewDatabaseTable, _closedWith.Action);
        Assert.Equal(database, _closedWith.Path);
        Assert.Same(people, _closedWith.DatabaseTable);

        await Execute(_dialog.GoToCommand);
        Assert.Equal(FindFilesAction.GoToPath, _closedWith.Action);
        Assert.Equal(database, _closedWith.Path);
        await Execute(_dialog.ShowInPaneCommand);
        Assert.Equal(database, Assert.Single(_closedWith.Paths));
    }

    [Fact]
    public async Task WorkflowViewsSqliteTableThenReopensSearch()
    {
        var database = Path.Combine(_root, "sample.db");
        var table = new DatabaseObjectInfo("people", DatabaseObjectKind.Table, "people", "CREATE TABLE people(name)");
        var source = new Mock<IFilesPanelViewModel>();
        source.Setup(p => p.CurrentDirectory).Returns(_root);
        var mediator = new Mock<IFilesOperationsMediator>();
        mediator.Setup(m => m.ActiveFilesPanelViewModel).Returns(source.Object);
        var dialogs = new Mock<IDialogService>();
        dialogs.SetupSequence(d => d.ShowDialogAsync<FindFilesDialogResult, FindFilesNavigationParameter>(
                nameof(FindFilesDialogViewModel), It.IsAny<FindFilesNavigationParameter>()))
            .ReturnsAsync(new FindFilesDialogResult
            {
                Action = FindFilesAction.ViewDatabaseTable, Path = database, DatabaseTable = table
            })
            .ReturnsAsync((FindFilesDialogResult) null);
        dialogs.Setup(d => d.ShowDialogAsync(nameof(TableViewerDialogViewModel),
                It.IsAny<TableViewerNavigationParameter>())).Returns(Task.CompletedTask);

        await FileSearchWorkflow.RunAsync(mediator.Object, dialogs.Object);

        dialogs.Verify(d => d.ShowDialogAsync(nameof(TableViewerDialogViewModel),
            It.Is<TableViewerNavigationParameter>(p => p.DatabasePath == database && p.DatabaseObject == table)), Times.Once);
        dialogs.Verify(d => d.ShowDialogAsync<FindFilesDialogResult, FindFilesNavigationParameter>(
            nameof(FindFilesDialogViewModel), It.IsAny<FindFilesNavigationParameter>()), Times.Exactly(2));
        dialogs.Verify(d => d.ShowDialogAsync(nameof(FileViewerDialogViewModel),
            It.IsAny<FileViewerNavigationParameter>()), Times.Never);
    }

    [Fact]
    public async Task WorkflowFeedsAndNavigatesCapturedSourcePaneEvenAfterActivePaneSwitches()
    {
        var file1 = Path.Combine(_root, "a", "x.txt");
        var file2 = Path.Combine(_root, "b", "y.txt");
        var source = new Mock<IFilesPanelViewModel>();
        var other = new Mock<IFilesPanelViewModel>();
        var search = new Mock<ISearchViewModel>();
        source.SetupAllProperties();
        source.Setup(p => p.SearchViewModel).Returns(search.Object);
        source.Setup(p => p.ShowOnlyPathsAsync(It.IsAny<IEnumerable<string>>())).Returns(Task.CompletedTask);
        source.Object.CurrentDirectory = _root;
        var mediator = new Mock<IFilesOperationsMediator>();
        mediator.SetupSequence(m => m.ActiveFilesPanelViewModel).Returns(source.Object).Returns(other.Object);
        mediator.Setup(m => m.OutputDirectory).Returns(_root);
        var dialogs = new Mock<IDialogService>();
        dialogs.Setup(d => d.ShowDialogAsync<FindFilesDialogResult, FindFilesNavigationParameter>(
                nameof(FindFilesDialogViewModel), It.IsAny<FindFilesNavigationParameter>()))
            .ReturnsAsync(new FindFilesDialogResult
            {
                Action = FindFilesAction.ShowResultsInPane, Paths = new[] {file1, file2}, SearchRoot = _root
            });

        await FileSearchWorkflow.RunAsync(mediator.Object, dialogs.Object);

        source.Verify(p => p.ShowOnlyPathsAsync(It.Is<IEnumerable<string>>(e => e.SequenceEqual(new[] {file1, file2}))),
            Times.Once);
        search.VerifySet(s => s.IsRecursiveSearchEnabled = true, Times.Once);
        Assert.Equal(_root, source.Object.CurrentDirectory);
        other.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task WorkflowViewsThenReopensDialogAndCleansPreview()
    {
        var source = new Mock<IFilesPanelViewModel>();
        source.SetupAllProperties();
        source.Object.CurrentDirectory = _root;
        var mediator = new Mock<IFilesOperationsMediator>();
        mediator.Setup(m => m.ActiveFilesPanelViewModel).Returns(source.Object);
        var cleaned = false;
        var dialogs = new Mock<IDialogService>();
        dialogs.SetupSequence(d => d.ShowDialogAsync<FindFilesDialogResult, FindFilesNavigationParameter>(
                nameof(FindFilesDialogViewModel), It.IsAny<FindFilesNavigationParameter>()))
            .ReturnsAsync(new FindFilesDialogResult
            {
                Action = FindFilesAction.ViewFile, Path = "p.txt", CleanupPreview = () => cleaned = true
            })
            .ReturnsAsync((FindFilesDialogResult) null);
        dialogs.Setup(d => d.ShowDialogAsync(nameof(FileViewerDialogViewModel), It.IsAny<FileViewerNavigationParameter>()))
            .Returns(Task.CompletedTask);

        await FileSearchWorkflow.RunAsync(mediator.Object, dialogs.Object);

        Assert.True(cleaned);
        dialogs.Verify(d => d.ShowDialogAsync<FindFilesDialogResult, FindFilesNavigationParameter>(
            nameof(FindFilesDialogViewModel), It.IsAny<FindFilesNavigationParameter>()), Times.Exactly(2));
    }

    [Fact]
    public async Task WorkflowRefusesArchivePane()
    {
        var source = new Mock<IFilesPanelViewModel>();
        source.Setup(p => p.HasVirtualPanel).Returns(true);
        var mediator = new Mock<IFilesOperationsMediator>();
        mediator.Setup(m => m.ActiveFilesPanelViewModel).Returns(source.Object);

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            FileSearchWorkflow.RunAsync(mediator.Object, Mock.Of<IDialogService>()));
    }
}
