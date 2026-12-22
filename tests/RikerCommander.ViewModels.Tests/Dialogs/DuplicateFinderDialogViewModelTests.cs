using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Reactive;
using System.Reactive.Threading.Tasks;
using RikerCommander.Services.Abstractions;
using RikerCommander.ViewModels.Implementations.Dialogs;
using RikerCommander.ViewModels.Implementations.Dialogs.NavigationParameters;
using RikerCommander.ViewModels.Services.Interfaces;
using Moq;
using ReactiveUI.Reactive;
using Xunit;

namespace RikerCommander.ViewModels.Tests.Dialogs;

public sealed class DuplicateFinderDialogViewModelTests : IDisposable
{
    private readonly string _root;

    public DuplicateFinderDialogViewModelTests()
    {
        _root = Path.Combine(Path.GetTempPath(), $"rikercommander-dupe-vm-{Guid.NewGuid():N}");
        Directory.CreateDirectory(_root);
    }

    public void Dispose()
    {
        try
        {
            Directory.Delete(_root, recursive: true);
        }
        catch (IOException)
        {
        }
    }

    private string WriteFile(string name, string content)
    {
        var path = Path.Combine(_root, name);
        File.WriteAllText(path, content);
        return path;
    }

    private static DuplicateFinderDialogViewModel CreateViewModel(
        Mock<ITrashCanService> trashCanService = null,
        Mock<ISystemDialogService> systemDialogService = null) =>
        new(
            (trashCanService ?? new Mock<ITrashCanService>()).Object,
            systemDialogService?.Object);

    [Fact]
    public void ActivateWithNoPathsShowsNoLocationMessage()
    {
        var viewModel = CreateViewModel();

        viewModel.Activate(new DuplicateFinderNavigationParameter(Array.Empty<string>()));

        Assert.Contains("No search location", viewModel.StatusMessage);
        Assert.Empty(viewModel.Rows);
    }

    [Fact]
    public void ActivateWithPathsPrefillsExportDirectory()
    {
        var viewModel = CreateViewModel();

        viewModel.Activate(new DuplicateFinderNavigationParameter(new[] {_root}));

        Assert.Equal(_root, viewModel.ExportDirectory);
        Assert.Contains("Ready to scan", viewModel.StatusMessage);
    }

    [Fact]
    public async Task ScanFindsDuplicatesAndMarksOnlyNonFirstEntriesSelected()
    {
        WriteFile("a.txt", "duplicate");
        WriteFile("b.txt", "duplicate");
        WriteFile("unique.txt", "singleton");
        var viewModel = CreateViewModel();
        viewModel.Activate(new DuplicateFinderNavigationParameter(new[] {_root}));

        await ((ReactiveCommand<Unit, Unit>) viewModel.ScanCommand).Execute().ToTask();

        Assert.Equal(2, viewModel.Rows.Count);
        Assert.Single(viewModel.Rows, row => row.IsFirstInGroup);
        Assert.Single(viewModel.Rows, row => !row.IsFirstInGroup && row.IsSelected);
        Assert.Contains("duplicate group", viewModel.StatusMessage);
    }

    [Fact]
    public async Task ScanWithInvalidMinimumSizeReportsError()
    {
        var viewModel = CreateViewModel();
        viewModel.Activate(new DuplicateFinderNavigationParameter(new[] {_root}));
        viewModel.MinimumSizeBytesText = "not-a-number";

        await ((ReactiveCommand<Unit, Unit>) viewModel.ScanCommand).Execute().ToTask();

        Assert.Contains("non-negative minimum", viewModel.StatusMessage);
        Assert.Empty(viewModel.Rows);
    }

    [Fact]
    public async Task MoveSelectedToTrashRemovesSelectedRowsAndDissolvesGroup()
    {
        WriteFile("a.txt", "duplicate");
        WriteFile("b.txt", "duplicate");
        var trashCanService = new Mock<ITrashCanService>();
        trashCanService
            .Setup(service => service.MoveToTrashAsync(
                It.IsAny<System.Collections.Generic.IReadOnlyList<string>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);
        var viewModel = CreateViewModel(trashCanService);
        viewModel.Activate(new DuplicateFinderNavigationParameter(new[] {_root}));
        await ((ReactiveCommand<Unit, Unit>) viewModel.ScanCommand).Execute().ToTask();
        Assert.Equal(2, viewModel.Rows.Count);

        await ((ReactiveCommand<Unit, Unit>) viewModel.MoveSelectedToTrashCommand).Execute().ToTask();

        Assert.Empty(viewModel.Rows);
        trashCanService.Verify(
            service => service.MoveToTrashAsync(
                It.Is<System.Collections.Generic.IReadOnlyList<string>>(paths => paths.Count == 1),
                It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Fact]
    public async Task MoveSelectedToTrashWithNothingSelectedReportsStatus()
    {
        var trashCanService = new Mock<ITrashCanService>();
        var viewModel = CreateViewModel(trashCanService);
        viewModel.Activate(new DuplicateFinderNavigationParameter(new[] {_root}));

        await ((ReactiveCommand<Unit, Unit>) viewModel.MoveSelectedToTrashCommand).Execute().ToTask();

        Assert.Contains("No duplicate files are selected", viewModel.StatusMessage);
        trashCanService.Verify(
            service => service.MoveToTrashAsync(
                It.IsAny<System.Collections.Generic.IReadOnlyList<string>>(), It.IsAny<CancellationToken>()),
            Times.Never);
    }

    [Fact]
    public void SelectNoneClearsAllSelections()
    {
        var viewModel = CreateViewModel();
        var row = new DuplicateFinderRow(1, Path.Combine(_root, "a.txt"), 10, DateTime.UtcNow, "hash", isFirstInGroup: false);
        viewModel.Rows.Add(row);
        Assert.True(row.IsSelected);

        ((ReactiveCommand<Unit, Unit>) viewModel.SelectNoneCommand).Execute().Subscribe();

        Assert.False(row.IsSelected);
    }

    [Fact]
    public async Task ExportWritesReportFileWithGroupsAndKeepMarkers()
    {
        WriteFile("a.txt", "duplicate");
        WriteFile("b.txt", "duplicate");
        var viewModel = CreateViewModel();
        viewModel.Activate(new DuplicateFinderNavigationParameter(new[] {_root}));
        await ((ReactiveCommand<Unit, Unit>) viewModel.ScanCommand).Execute().ToTask();
        viewModel.ExportDirectory = _root;
        viewModel.ExportFileName = "report.txt";

        await ((ReactiveCommand<Unit, Unit>) viewModel.ExportCommand).Execute().ToTask();

        var exportPath = Path.Combine(_root, "report.txt");
        Assert.True(File.Exists(exportPath));
        var content = await File.ReadAllTextAsync(exportPath);
        Assert.Contains("Group 1", content);
        Assert.Contains("[keep]", content);
        Assert.Contains("[dupe]", content);
    }

    [Fact]
    public async Task ExportWithoutResultsReportsStatus()
    {
        var viewModel = CreateViewModel();
        viewModel.Activate(new DuplicateFinderNavigationParameter(new[] {_root}));

        await ((ReactiveCommand<Unit, Unit>) viewModel.ExportCommand).Execute().ToTask();

        Assert.Contains("no results to export", viewModel.StatusMessage);
    }

    [Fact]
    public async Task ExportWithInvalidFileNameReportsStatus()
    {
        WriteFile("a.txt", "duplicate");
        WriteFile("b.txt", "duplicate");
        var viewModel = CreateViewModel();
        viewModel.Activate(new DuplicateFinderNavigationParameter(new[] {_root}));
        await ((ReactiveCommand<Unit, Unit>) viewModel.ScanCommand).Execute().ToTask();
        viewModel.ExportDirectory = _root;
        viewModel.ExportFileName = Path.Combine("nested", "report.txt");

        await ((ReactiveCommand<Unit, Unit>) viewModel.ExportCommand).Execute().ToTask();

        Assert.Contains("without a directory path", viewModel.StatusMessage);
    }
}
