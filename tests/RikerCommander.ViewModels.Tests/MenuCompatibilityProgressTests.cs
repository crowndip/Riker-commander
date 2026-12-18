using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Reactive;
using System.Reactive.Linq;
using System.Reactive.Threading.Tasks;
using System.Threading.Tasks;
using Moq;
using ReactiveUI.Reactive;
using RikerCommander.Avalonia.Interfaces;
using RikerCommander.Services.Abstractions;
using RikerCommander.Services.Abstractions.Operations;
using RikerCommander.ViewModels.Implementations.Dialogs;
using RikerCommander.ViewModels.Implementations.Dialogs.NavigationParameters;
using RikerCommander.ViewModels.Implementations.Dialogs.Results;
using RikerCommander.ViewModels.Implementations.MainWindow;
using RikerCommander.ViewModels.Implementations.Menu;
using RikerCommander.ViewModels.Interfaces.MainWindow.FilePanels;
using RikerCommander.ViewModels.Interfaces.MainWindow.FilePanels.Nodes;
using RikerCommander.ViewModels.Services.Interfaces;
using Xunit;

namespace RikerCommander.ViewModels.Tests;

public class MenuCompatibilityProgressTests
{
    private readonly Mock<IFilesPanelViewModel> _source = new();
    private readonly Mock<IFilesPanelViewModel> _target = new();
    private readonly Mock<IFilesOperationsMediator> _mediator = new();
    private readonly Mock<IDialogService> _dialogs = new(MockBehavior.Strict);
    private readonly Mock<ISystemDialogService> _systemDialogs = new(MockBehavior.Strict);
    private readonly Mock<IClipboardService> _clipboard = new(MockBehavior.Strict);
    private readonly Mock<IPathService> _paths = new(MockBehavior.Strict);
    private readonly Mock<IResourceOpeningService> _opening = new(MockBehavior.Strict);
    private readonly Mock<IOperationsService> _operations = new();

    public MenuCompatibilityProgressTests()
    {
        _source.SetupGet(panel => panel.SelectedFileSystemNodes).Returns(new List<IFileSystemNodeViewModel>());
        _mediator.SetupGet(value => value.ActiveFilesPanelViewModel).Returns(_source.Object);
        _mediator.SetupGet(value => value.InactiveFilesPanelViewModel).Returns(_target.Object);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task GroupMarkingUsesGridFacingSelectionPath(bool select)
    {
        var text = FileNode("a.txt");
        var log = FileNode("b.log");
        var parent = new Mock<IDirectoryViewModel>();
        parent.SetupGet(node => node.IsParentDirectory).Returns(true);
        parent.SetupGet(node => node.FullName).Returns("parent.txt");
        _source.SetupGet(panel => panel.FileSystemNodes).Returns(new IFileSystemNodeViewModel[] {text, log, parent.Object});
        _source.SetupGet(panel => panel.SelectedFileSystemNodes)
            .Returns(select ? new List<IFileSystemNodeViewModel> {log} : new List<IFileSystemNodeViewModel> {text, log});
        Prompt("*.txt");
        string[] marked = null;
        _source.Setup(panel => panel.SetSelectedPaths(It.IsAny<IEnumerable<string>>()))
            .Callback<IEnumerable<string>>(paths => marked = paths.ToArray());

        await ExecuteAsync(select ? MenuCommandIds.SelectGroup : MenuCommandIds.UnselectGroup);

        Assert.Equal(select ? new[] {"b.log", "a.txt"} : new[] {"b.log"}, marked);
        Assert.Equal(select ? 1 : 2, _source.Object.SelectedFileSystemNodes.Count);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public async Task GroupSelectionHonorsDirectoryAndCasePolicies(bool includeDirectories, bool caseSensitive)
    {
        var directory = new Mock<IDirectoryViewModel>();
        directory.SetupGet(node => node.FullName).Returns("folder.txt");
        directory.SetupGet(node => node.FullPath).Returns("folder.txt");
        var parent = new Mock<IDirectoryViewModel>();
        parent.SetupGet(node => node.IsParentDirectory).Returns(true);
        parent.SetupGet(node => node.FullName).Returns("parent.txt");
        _source.SetupGet(panel => panel.FileSystemNodes)
            .Returns(new IFileSystemNodeViewModel[] {FileNode("UPPER.TXT"), FileNode("lower.txt"), directory.Object, parent.Object});
        _dialogs.Setup(service => service.ShowDialogAsync<TextInputDialogResult, TextInputNavigationParameter>(
                nameof(TextInputDialogViewModel), It.Is<TextInputNavigationParameter>(parameter => parameter.ShowSelectionOptions)))
            .ReturnsAsync(new TextInputDialogResult("*.txt", includeDirectories, caseSensitive));
        string[] selected = null;
        _source.Setup(panel => panel.SetSelectedPaths(It.IsAny<IEnumerable<string>>()))
            .Callback<IEnumerable<string>>(paths => selected = paths.ToArray());

        await ExecuteAsync(MenuCommandIds.SelectGroup);

        var expected = new List<string> {"lower.txt"};
        if (!caseSensitive) expected.Add("UPPER.TXT");
        if (includeDirectories) expected.Add("folder.txt");
        Assert.Equal(expected.OrderBy(name => name), selected.OrderBy(name => name));
    }

    [Fact]
    public async Task LoadSelectionUsesGridFacingSelectionPath()
    {
        var root = Directory.CreateTempSubdirectory("riker-load-marks-");
        try
        {
            var path = Path.Combine(root.FullName, "selection.txt");
            await File.WriteAllTextAsync(path, "\"wanted.txt\"\nmissing.txt\n");
            var wanted = FileNode(Path.Combine(root.FullName, "wanted.txt"));
            _source.SetupGet(panel => panel.CurrentDirectory).Returns(root.FullName);
            _source.SetupGet(panel => panel.FileSystemNodes).Returns(new[] {wanted, FileNode(Path.Combine(root.FullName, "other.log"))});
            _systemDialogs.Setup(service => service.OpenFileAsync(It.IsAny<string>())).ReturnsAsync(path);
            string[] marked = null;
            _source.Setup(panel => panel.SetSelectedPaths(It.IsAny<IEnumerable<string>>()))
                .Callback<IEnumerable<string>>(paths => marked = paths.ToArray());

            await ExecuteAsync(MenuCommandIds.LoadSelectionFromFile);

            Assert.Equal(new[] {wanted.FullPath}, marked);
            _opening.VerifyNoOtherCalls();
        }
        finally
        {
            root.Delete(true);
        }
    }

    [Theory]
    [InlineData(MenuCommandIds.CopyNameColumns, false, false)]
    [InlineData(MenuCommandIds.CopyFullPathColumns, true, false)]
    [InlineData(MenuCommandIds.CopyNetworkPathColumns, true, true)]
    public async Task DetailsExportIncludesVisibleCustomColumnsAndExactDirectorySize(
        string route, bool fullPath, bool networkPath)
    {
        var file = new Mock<IFileViewModel>();
        file.SetupGet(node => node.FullName).Returns("file.txt");
        file.SetupGet(node => node.FullPath).Returns(@"Z:\folder\file.txt");
        file.SetupGet(node => node.Size).Returns(9000000001L);
        file.SetupGet(node => node.CustomColumn1).Returns("provider value");
        file.SetupGet(node => node.CustomColumn2).Returns("hidden");
        file.SetupGet(node => node.CustomColumn3).Returns("third");
        file.SetupGet(node => node.CustomColumn4).Returns(string.Empty);
        var directory = new Mock<IDirectoryViewModel>();
        directory.SetupGet(node => node.FullName).Returns("folder");
        directory.SetupGet(node => node.FullPath).Returns(@"Z:\folder\sub");
        directory.SetupGet(node => node.CalculatedSize).Returns(10000000002L);
        _source.SetupGet(panel => panel.SelectedFileSystemNodes)
            .Returns(new List<IFileSystemNodeViewModel> {file.Object, directory.Object});
        _source.SetupGet(panel => panel.ShowSizeColumn).Returns(true);
        _source.SetupGet(panel => panel.ShowCustomColumn1).Returns(true);
        _source.SetupGet(panel => panel.ShowCustomColumn3).Returns(true);
        _source.SetupGet(panel => panel.ShowCustomColumn4).Returns(true);
        _paths.Setup(service => service.GetNetworkPath(file.Object.FullPath)).Returns(@"\\server\share\folder\file.txt");
        _paths.Setup(service => service.GetNetworkPath(directory.Object.FullPath)).Returns(@"\\server\share\folder\sub");
        string actual = null;
        _clipboard.Setup(service => service.SetTextAsync(It.IsAny<string>()))
            .Callback<string>(text => actual = text).Returns(Task.CompletedTask);

        await ExecuteAsync(route);

        var names = networkPath ? new[] {@"\\server\share\folder\file.txt", @"\\server\share\folder\sub"}
            : fullPath ? new[] {file.Object.FullPath, directory.Object.FullPath} : new[] {"file.txt", "folder"};
        Assert.Equal(names[0] + "\t9000000001\tprovider value\tthird\t" + Environment.NewLine +
                     names[1] + "\t10000000002\t\t\t", actual);
        Assert.All(actual.Split(Environment.NewLine), line => Assert.Equal(5, line.Split('\t').Length));
        _paths.Verify(service => service.GetNetworkPath(It.IsAny<string>()), networkPath ? Times.Exactly(2) : Times.Never());
    }

    [Fact]
    public async Task NetworkNameExportResolvesEverySelectedPath()
    {
        _source.SetupGet(panel => panel.SelectedFileSystemNodes)
            .Returns(new List<IFileSystemNodeViewModel> {FileNode(@"Z:\a.txt"), FileNode(@"Z:\b.txt")});
        _paths.Setup(service => service.GetNetworkPath(@"Z:\a.txt")).Returns(@"\\host\share\a.txt");
        _paths.Setup(service => service.GetNetworkPath(@"Z:\b.txt")).Returns(@"\\host\share\b.txt");
        string actual = null;
        _clipboard.Setup(service => service.SetTextAsync(It.IsAny<string>()))
            .Callback<string>(text => actual = text).Returns(Task.CompletedTask);

        await ExecuteAsync(MenuCommandIds.CopyNetworkPath);

        Assert.Equal(@"\\host\share\a.txt" + Environment.NewLine + @"\\host\share\b.txt", actual);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task SamePaneCopyUsesRequestedNameAndCancelHasNoSideEffects(bool cancel)
    {
        var root = Directory.CreateTempSubdirectory("riker-copy-as-");
        try
        {
            var source = Path.Combine(root.FullName, "original.txt");
            await File.WriteAllTextAsync(source, "original bytes");
            _source.SetupGet(panel => panel.CurrentDirectory).Returns(root.FullName);
            _source.SetupGet(panel => panel.SelectedFileSystemNodes)
                .Returns(new List<IFileSystemNodeViewModel> {FileNode(source)});
            var plan = new FileTransferDialogResult(new Dictionary<string, string>
                {[source] = Path.Combine(root.FullName, "chosen.txt")});
            _dialogs.Setup(service => service.ShowDialogAsync<FileTransferDialogResult, FileTransferNavigationParameter>(
                    nameof(FileTransferDialogViewModel), It.Is<FileTransferNavigationParameter>(parameter =>
                        parameter.SourceDirectory == root.FullName && parameter.DestinationDirectory == root.FullName)))
                .ReturnsAsync(cancel ? null : plan);
            _operations.SetReturnsDefault(Task.FromResult(true));

            await ExecuteAsync(MenuCommandIds.CopySamePanel);

            Assert.Equal(new[] {"original.txt"}, Directory.GetFiles(root.FullName).Select(Path.GetFileName));
            Assert.Equal("original bytes", await File.ReadAllTextAsync(source));
            if (cancel)
            {
                _operations.VerifyNoOtherCalls();
            }
            else
            {
                var invocation = Assert.Single(_operations.Invocations, call => call.Method.Name == nameof(IOperationsService.CopyAsync));
                var destinations = Assert.IsAssignableFrom<IReadOnlyDictionary<string, string>>(invocation.Arguments[0]);
                Assert.Equal(Path.Combine(root.FullName, "chosen.txt"), destinations[source]);
            }
            _opening.VerifyNoOtherCalls();
        }
        finally
        {
            root.Delete(true);
        }
    }

    [Fact]
    public async Task CancellingMultiItemSamePanePlanQueuesNothing()
    {
        var root = Directory.CreateTempSubdirectory("riker-copy-cancel-");
        try
        {
            var first = Path.Combine(root.FullName, "one.txt");
            var second = Path.Combine(root.FullName, "two.txt");
            await File.WriteAllTextAsync(first, "one");
            await File.WriteAllTextAsync(second, "two");
            _source.SetupGet(panel => panel.CurrentDirectory).Returns(root.FullName);
            _source.SetupGet(panel => panel.SelectedFileSystemNodes)
                .Returns(new List<IFileSystemNodeViewModel> {FileNode(first), FileNode(second)});
            _dialogs.Setup(service => service.ShowDialogAsync<FileTransferDialogResult, FileTransferNavigationParameter>(
                    nameof(FileTransferDialogViewModel), It.Is<FileTransferNavigationParameter>(parameter => parameter.Sources.Count == 2)))
                .ReturnsAsync((FileTransferDialogResult) null);

            await ExecuteAsync(MenuCommandIds.CopySamePanel);

            Assert.Equal(new[] {"one.txt", "two.txt"}, Directory.GetFiles(root.FullName).Select(Path.GetFileName).OrderBy(name => name));
            _operations.VerifyNoOtherCalls();
        }
        finally
        {
            root.Delete(true);
        }
    }

    [Theory]
    [InlineData(MenuCommandIds.Edit)]
    [InlineData(MenuCommandIds.CutClipboard)]
    [InlineData(MenuCommandIds.PasteClipboard)]
    [InlineData(MenuCommandIds.CopySamePanel)]
    [InlineData(MenuCommandIds.ShowProperties)]
    [InlineData(MenuCommandIds.ShareDirectory)]
    public async Task RemotePaneRejectsUnsupportedActionsInsteadOfUsingHiddenLocalPane(string route)
    {
        using var remote = new FtpRemotePanelViewModel(new Uri("ftp://example.invalid/"), new NetworkCredential(),
            null, null, null, null, null, null, false, null, null, null);
        _mediator.SetupGet(value => value.RemotePanelViewModel).Returns(remote);
        _mediator.SetupGet(value => value.RemotePanelOwner).Returns(_source.Object);
        var menu = CreateMenu();
        var command = (ReactiveCommand<string, Unit>) menu.MenuCommand;
        var reported = new TaskCompletionSource<Exception>();
        using var errors = command.ThrownExceptions.Subscribe(error => reported.TrySetResult(error));

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(() => command.Execute(route).ToTask());

        Assert.Same(exception, await reported.Task.WaitAsync(TimeSpan.FromSeconds(5)));
        Assert.Contains("not supported in the remote pane", exception.Message);
        _source.VerifyGet(panel => panel.SelectedFileSystemNodes, Times.Never());
        _dialogs.VerifyNoOtherCalls();
        _clipboard.VerifyNoOtherCalls();
        _opening.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task MarkNewerHidesIdenticalFilesAndMarksNewerOrMissingFilesInBothPanes()
    {
        _source.SetupGet(panel => panel.FileSystemNodes).Returns(new[]
        {
            FileNode("same.txt", 1, 0), FileNode("source-newer.txt", 1, 1), FileNode("target-newer.txt", 1, -1),
            FileNode("size-diff.txt", 2, 0), FileNode("source-only.txt")
        });
        _target.SetupGet(panel => panel.FileSystemNodes).Returns(new[]
        {
            FileNode("same.txt", 1, 0), FileNode("source-newer.txt", 1, 0), FileNode("target-newer.txt", 1, 0),
            FileNode("size-diff.txt", 1, 0), FileNode("target-only.txt")
        });
        _source.Setup(panel => panel.ShowOnlyPathsAndSelectAsync(It.IsAny<IEnumerable<string>>(), It.IsAny<IEnumerable<string>>()))
            .Returns(Task.CompletedTask);
        _target.Setup(panel => panel.ShowOnlyPathsAndSelectAsync(It.IsAny<IEnumerable<string>>(), It.IsAny<IEnumerable<string>>()))
            .Returns(Task.CompletedTask);

        await ExecuteAsync(MenuCommandIds.MarkNewerDifferent);

        _source.Verify(panel => panel.ShowOnlyPathsAndSelectAsync(
            It.Is<IEnumerable<string>>(paths => paths.OrderBy(path => path).SequenceEqual(
                new[] {"size-diff.txt", "source-newer.txt", "source-only.txt", "target-newer.txt"}.OrderBy(path => path))),
            It.Is<IEnumerable<string>>(paths => paths.OrderBy(path => path).SequenceEqual(
                new[] {"source-newer.txt", "source-only.txt"}.OrderBy(path => path)))), Times.Once());
        _target.Verify(panel => panel.ShowOnlyPathsAndSelectAsync(
            It.Is<IEnumerable<string>>(paths => paths.OrderBy(path => path).SequenceEqual(
                new[] {"size-diff.txt", "source-newer.txt", "target-newer.txt", "target-only.txt"}.OrderBy(path => path))),
            It.Is<IEnumerable<string>>(paths => paths.OrderBy(path => path).SequenceEqual(
                new[] {"target-newer.txt", "target-only.txt"}.OrderBy(path => path)))), Times.Once());
        _opening.VerifyNoOtherCalls();
    }

    [Theory]
    [InlineData(MenuCommandIds.SelectGroup, false)]
    [InlineData(MenuCommandIds.SelectGroupWithDirectories, true)]
    [InlineData(MenuCommandIds.UnselectGroup, true)]
    [InlineData(MenuCommandIds.UnselectGroupFilesOnly, false)]
    public async Task GroupSelectionUsesDirectoryDefaultsAndShiftOverrides(string route, bool includesDirectories)
    {
        _source.SetupGet(panel => panel.FileSystemNodes).Returns(Array.Empty<IFileSystemNodeViewModel>());
        Prompt("*.*");

        await ExecuteAsync(route);

        _dialogs.Verify(service => service.ShowDialogAsync<TextInputDialogResult, TextInputNavigationParameter>(
            nameof(TextInputDialogViewModel), It.Is<TextInputNavigationParameter>(parameter =>
                parameter.IncludeDirectories == includesDirectories)), Times.Once());
    }

    private void Prompt(string text) => _dialogs.Setup(service =>
            service.ShowDialogAsync<TextInputDialogResult, TextInputNavigationParameter>(
                nameof(TextInputDialogViewModel), It.IsAny<TextInputNavigationParameter>()))
        .ReturnsAsync(text is null ? null : new TextInputDialogResult(text));

    private MenuViewModel CreateMenu() => new(Mock.Of<IApplicationCloser>(), _dialogs.Object, _mediator.Object,
        null, _clipboard.Object, _systemDialogs.Object, _opening.Object, null, null, null,
        pathService: _paths.Object, operationsService: _operations.Object);

    private async Task ExecuteAsync(string route) => await ((ReactiveCommand<string, Unit>) CreateMenu().MenuCommand).Execute(route);

    private static IFileViewModel FileNode(string path, long size = 1, int day = 0)
    {
        var node = new Mock<IFileViewModel>();
        node.SetupGet(value => value.FullPath).Returns(path);
        node.SetupGet(value => value.FullName).Returns(Path.GetFileName(path));
        node.SetupGet(value => value.Size).Returns(size);
        node.SetupGet(value => value.LastModifiedDateTime).Returns(DateTime.UnixEpoch.AddDays(day));
        return node.Object;
    }
}
