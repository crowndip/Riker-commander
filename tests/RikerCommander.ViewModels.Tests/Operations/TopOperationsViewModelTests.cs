using System.Collections.Generic;
using System.IO;
using System.Reactive;
using System.Reactive.Linq;
using System.Threading.Tasks;
using ReactiveUI.Reactive;
using RikerCommander.ViewModels.Interfaces.MainWindow.FilePanels;
using RikerCommander.Services.Abstractions;
using RikerCommander.Services.Abstractions.Archive;
using RikerCommander.Services.Abstractions.Models.Archive;
using RikerCommander.Services.Abstractions.Models.Enums;
using System.Threading;
using RikerCommander.ViewModels.Implementations.Dialogs;
using RikerCommander.ViewModels.Implementations.Dialogs.NavigationParameters;
using RikerCommander.ViewModels.Implementations.Dialogs.Results;
using RikerCommander.ViewModels.Implementations.MainWindow.Operations;
using RikerCommander.ViewModels.Services.Interfaces;
using Moq;
using Moq.AutoMock;
using Xunit;

namespace RikerCommander.ViewModels.Tests.Operations;

public class TopOperationsViewModelTests
{
    private const string Directory = "Directory";
    private const string FileToArchive = "FileToArchive";
    private const string DirectoryToArchive = "DirectoryToArchive";
    private const string ArchivePath = "ArchivePath";
    private const string NewArchivePath = "NewArchivePath";

    private readonly AutoMocker _autoMocker;

    public TopOperationsViewModelTests()
    {
        _autoMocker = new AutoMocker();
    }

    [Fact]
    public void TestPackCommand()
    {
        const ArchiveType archiveType = ArchiveType.TarGz;
        var nodes = new[] {FileToArchive, DirectoryToArchive};
        _autoMocker
            .Setup<INodesSelectionService, IReadOnlyList<string>>(m => m.SelectedNodes)
            .Returns(nodes);
        _autoMocker
            .Setup<IDirectoryService, string>(m => m.SelectedDirectory)
            .Returns(Directory);
        _autoMocker
            .Setup<IPathService, string>(m => m.Combine(Directory, FileToArchive))
            .Returns(ArchivePath);
        _autoMocker
            .Setup<IDialogService, Task<CreateArchiveDialogResult>>(m => m.ShowDialogAsync<CreateArchiveDialogResult, CreateArchiveNavigationParameter>(
                nameof(CreateArchiveDialogViewModel), It.Is<CreateArchiveNavigationParameter>(p =>
                    !p.IsPackingSingleFile && p.DefaultArchivePath == ArchivePath)))
            .ReturnsAsync(new CreateArchiveDialogResult(NewArchivePath, archiveType, 9));
        _autoMocker
            .Setup<IArchiveService>(m => m.PackAsync(
                It.Is<IReadOnlyList<string>>(l =>
                    l.Count == nodes.Length
                    && l[0] == FileToArchive
                    && l[1] == DirectoryToArchive), NewArchivePath, archiveType, 9))
            .Verifiable();

        var viewModel = _autoMocker.CreateInstance<TopOperationsViewModel>();

        Assert.True(viewModel.PackCommand.CanExecute(null));
        viewModel.PackCommand.Execute(null);

        _autoMocker
            .Verify<IArchiveService>(m => m.PackAsync(
                It.Is<IReadOnlyList<string>>(l =>
                    l.Count == nodes.Length
                    && l[0] == FileToArchive
                    && l[1] == DirectoryToArchive), NewArchivePath, archiveType, 9), Times.Once);
    }

    [Fact]
    public void TestPackCommandNoFiles()
    {
        _autoMocker
            .Setup<INodesSelectionService, IReadOnlyList<string>>(m => m.SelectedNodes)
            .Returns(new List<string>());
        _autoMocker
            .Setup<IDialogService, Task<CreateArchiveDialogResult>>(m => m.ShowDialogAsync<CreateArchiveDialogResult, CreateArchiveNavigationParameter>(
                nameof(CreateArchiveDialogViewModel), It.IsAny<CreateArchiveNavigationParameter>()))
            .Verifiable();

        var viewModel = _autoMocker.CreateInstance<TopOperationsViewModel>();

        Assert.True(viewModel.PackCommand.CanExecute(null));
        viewModel.PackCommand.Execute(null);

        _autoMocker
            .Verify<IDialogService, Task<CreateArchiveDialogResult>>(m => m.ShowDialogAsync<CreateArchiveDialogResult, CreateArchiveNavigationParameter>(
                    nameof(CreateArchiveDialogViewModel), It.IsAny<CreateArchiveNavigationParameter>()),
                Times.Never);
    }

    [Fact]
    public void TestPackCommandCancel()
    {
        var nodes = new[] {FileToArchive, DirectoryToArchive};
        _autoMocker
            .Setup<INodesSelectionService, IReadOnlyList<string>>(m => m.SelectedNodes)
            .Returns(nodes);
        _autoMocker
            .Setup<IDirectoryService, string>(m => m.SelectedDirectory)
            .Returns(Directory);
        _autoMocker
            .Setup<IPathService, string>(m => m.Combine(Directory, FileToArchive))
            .Returns(ArchivePath);
        _autoMocker
            .Setup<IDialogService, Task<CreateArchiveDialogResult>>(m => m.ShowDialogAsync<CreateArchiveDialogResult, CreateArchiveNavigationParameter>(
                nameof(CreateArchiveDialogViewModel), It.Is<CreateArchiveNavigationParameter>(p =>
                    !p.IsPackingSingleFile && p.DefaultArchivePath == ArchivePath)))
            .ReturnsAsync((CreateArchiveDialogResult) null);
        _autoMocker
            .Setup<IArchiveService>(m => m.PackAsync(
                It.IsAny<IReadOnlyList<string>>(), It.IsAny<string>(), It.IsAny<ArchiveType>(), It.IsAny<int>()))
            .Verifiable();

        var viewModel = _autoMocker.CreateInstance<TopOperationsViewModel>();

        Assert.True(viewModel.PackCommand.CanExecute(null));
        viewModel.PackCommand.Execute(null);

        _autoMocker
            .Verify<IArchiveService>(m => m.PackAsync(
                    It.IsAny<IReadOnlyList<string>>(), It.IsAny<string>(), It.IsAny<ArchiveType>(), It.IsAny<int>()),
                Times.Never);
    }

    [Fact]
    public void TestExtractCommandNoFiles()
    {
        var nodes = new[] {FileToArchive, DirectoryToArchive};
        _autoMocker
            .Setup<INodesSelectionService, IReadOnlyList<string>>(m => m.SelectedNodes)
            .Returns(nodes);
        _autoMocker
            .Setup<ISystemDialogService>(m => m.GetDirectoryAsync(null))
            .Verifiable();

        var viewModel = _autoMocker.CreateInstance<TopOperationsViewModel>();

        Assert.True(viewModel.ExtractCommand.CanExecute(null));
        viewModel.ExtractCommand.Execute(null);

        _autoMocker
            .Verify<ISystemDialogService>(m => m.GetDirectoryAsync(null),
                Times.Never);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" ")]
    public void TestExtractCommandCancel(string directory)
    {
        var nodes = new[] {FileToArchive, DirectoryToArchive};
        _autoMocker
            .Setup<INodesSelectionService, IReadOnlyList<string>>(m => m.SelectedNodes)
            .Returns(nodes);
        _autoMocker
            .Setup<IArchiveService, bool>(m => m.CheckIfNodeIsArchive(FileToArchive))
            .Returns(true);
        _autoMocker
            .Setup<ISystemDialogService, Task<string>>(m => m.GetDirectoryAsync(null))
            .ReturnsAsync(directory);

        var viewModel = _autoMocker.CreateInstance<TopOperationsViewModel>();

        Assert.True(viewModel.ExtractCommand.CanExecute(null));
        viewModel.ExtractCommand.Execute(null);

        _autoMocker
            .Verify<IArchiveService>(m => m.ExtractAsync(It.IsAny<string>(),
                    It.IsAny<string>()),
                Times.Never);
    }

    [Fact]
    public void TestExtractCommand()
    {
        var nodes = new[] {FileToArchive, DirectoryToArchive};
        _autoMocker
            .Setup<INodesSelectionService, IReadOnlyList<string>>(m => m.SelectedNodes)
            .Returns(nodes);
        _autoMocker
            .Setup<IArchiveService, bool>(m => m.CheckIfNodeIsArchive(FileToArchive))
            .Returns(true);
        _autoMocker
            .Setup<ISystemDialogService, Task<string>>(m => m.GetDirectoryAsync(null))
            .ReturnsAsync(Directory);
        _autoMocker
            .Setup<IArchiveService, Task<IReadOnlyList<ArchiveEntryInfo>>>(m => m.ListEntriesAsync(
                FileToArchive, It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new[] {new ArchiveEntryInfo("selected.txt", false, 10, 5)});
        _autoMocker
            .Setup<IDialogService, Task<ExtractArchiveDialogResult>>(m => m.ShowDialogAsync<ExtractArchiveDialogResult, ExtractArchiveNavigationParameter>(
                nameof(ExtractArchiveDialogViewModel), It.IsAny<ExtractArchiveNavigationParameter>()))
            .ReturnsAsync(new ExtractArchiveDialogResult(new[] {"selected.txt"}));
        _autoMocker
            .Setup<IArchiveService>(m => m.ExtractSelectedAsync(
                FileToArchive, Directory, It.IsAny<IReadOnlyCollection<string>>()))
            .Verifiable();

        var viewModel = _autoMocker.CreateInstance<TopOperationsViewModel>();

        Assert.True(viewModel.ExtractCommand.CanExecute(null));
        viewModel.ExtractCommand.Execute(null);

        _autoMocker
            .Verify<IArchiveService>(m => m.ExtractSelectedAsync(
                    FileToArchive,
                    Directory,
                    It.Is<IReadOnlyCollection<string>>(entries => entries.Count == 1)),
                Times.Once);
    }

    [Fact]
    public void TestExtractCommand_WhenArchiveRequiresPassword_PromptsAndListsWithTheSuppliedPassword()
    {
        var nodes = new[] {FileToArchive};
        _autoMocker
            .Setup<INodesSelectionService, IReadOnlyList<string>>(m => m.SelectedNodes)
            .Returns(nodes);
        _autoMocker
            .Setup<IArchiveService, bool>(m => m.CheckIfNodeIsArchive(FileToArchive))
            .Returns(true);
        _autoMocker
            .Setup<ISystemDialogService, Task<string>>(m => m.GetDirectoryAsync(null))
            .ReturnsAsync(Directory);
        _autoMocker
            .Setup<IArchiveService, Task<IReadOnlyList<ArchiveEntryInfo>>>(m => m.ListEntriesAsync(
                FileToArchive, null, It.IsAny<CancellationToken>()))
            .ThrowsAsync(new System.Security.Cryptography.CryptographicException(
                "No password supplied for encrypted zip."));
        _autoMocker
            .Setup<IArchiveService, Task<IReadOnlyList<ArchiveEntryInfo>>>(m => m.ListEntriesAsync(
                FileToArchive, "secret", It.IsAny<CancellationToken>()))
            .ReturnsAsync(new[] {new ArchiveEntryInfo("selected.txt", false, 10, 5)});
        _autoMocker
            .Setup<IDialogService, Task<TextInputDialogResult>>(m => m.ShowDialogAsync<TextInputDialogResult, TextInputNavigationParameter>(
                nameof(TextInputDialogViewModel), It.IsAny<TextInputNavigationParameter>()))
            .ReturnsAsync(new TextInputDialogResult("secret"));
        _autoMocker
            .Setup<IDialogService, Task<ExtractArchiveDialogResult>>(m => m.ShowDialogAsync<ExtractArchiveDialogResult, ExtractArchiveNavigationParameter>(
                nameof(ExtractArchiveDialogViewModel), It.IsAny<ExtractArchiveNavigationParameter>()))
            .ReturnsAsync(new ExtractArchiveDialogResult(new[] {"selected.txt"}));
        _autoMocker
            .Setup<IArchiveService>(m => m.ExtractSelectedAsync(
                FileToArchive, Directory, It.IsAny<IReadOnlyCollection<string>>(), "secret"))
            .Verifiable();

        var viewModel = _autoMocker.CreateInstance<TopOperationsViewModel>();

        viewModel.ExtractCommand.Execute(null);

        _autoMocker
            .Verify<IArchiveService>(m => m.ExtractSelectedAsync(
                    FileToArchive,
                    Directory,
                    It.Is<IReadOnlyCollection<string>>(entries => entries.Count == 1),
                    "secret"),
                Times.Once);
    }

    [Fact]
    public void TestOpenTerminalCommand()
    {
        _autoMocker
            .Setup<ITerminalService>(m => m.Open(Directory))
            .Verifiable();
        _autoMocker
            .Setup<IDirectoryService, string>(m => m.SelectedDirectory)
            .Returns(Directory);

        var viewModel = _autoMocker.CreateInstance<TopOperationsViewModel>();

        Assert.True(viewModel.OpenTerminalCommand.CanExecute(null));
        viewModel.OpenTerminalCommand.Execute(null);

        _autoMocker.Verify<ITerminalService>(m => m.Open(Directory), Times.Once);
    }

    [Fact]
    public async Task TestSearchCommand()
    {
        var panel = new Mock<IFilesPanelViewModel>();
        panel.SetupGet(value => value.CurrentDirectory).Returns(Path.GetTempPath());
        _autoMocker.Setup<IFilesOperationsMediator, IFilesPanelViewModel>(m => m.ActiveFilesPanelViewModel).Returns(panel.Object);
        _autoMocker.Setup<IDialogService, Task<FindFilesDialogResult>>(m =>
                m.ShowDialogAsync<FindFilesDialogResult, FindFilesNavigationParameter>(
                    nameof(FindFilesDialogViewModel), It.IsAny<FindFilesNavigationParameter>()))
            .ReturnsAsync((FindFilesDialogResult) null);
        var viewModel = _autoMocker.CreateInstance<TopOperationsViewModel>();

        await ((ReactiveCommand<Unit, Unit>) viewModel.SearchCommand).Execute();

        _autoMocker.Verify<IDialogService>(m => m.ShowDialogAsync<FindFilesDialogResult, FindFilesNavigationParameter>(
            nameof(FindFilesDialogViewModel), It.IsAny<FindFilesNavigationParameter>()), Times.Once);
        _autoMocker.Verify<IFilesOperationsMediator>(m => m.ToggleSearchPanelVisibility(), Times.Never);
    }
}