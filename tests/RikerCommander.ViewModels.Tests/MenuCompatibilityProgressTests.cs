using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Reactive;
using System.Reactive.Linq;
using System.Reactive.Threading.Tasks;
using System.Threading.Tasks;
using System.Windows.Input;
using Moq;
using ReactiveUI.Reactive;
using RikerCommander.Avalonia.Interfaces;
using RikerCommander.Services.Abstractions;
using RikerCommander.Services.Abstractions.Operations;
using RikerCommander.Services.Abstractions.Models.Enums;
using RikerCommander.ViewModels.Interfaces.MainWindow.FilePanels.Tabs;
using RikerCommander.ViewModels.Implementations.Dialogs;
using RikerCommander.ViewModels.Implementations.Dialogs.Models;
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
    private readonly Mock<IShellOpenWithService> _shellOpenWith = new();

    public MenuCompatibilityProgressTests()
    {
        _source.SetupGet(panel => panel.SelectedFileSystemNodes).Returns(new List<IFileSystemNodeViewModel>());
        _systemDialogs.Setup(service => service.GetFileAsync(It.IsAny<string>()))
            .ReturnsAsync((string suggestedPath) => suggestedPath);
        _mediator.SetupGet(value => value.ActiveFilesPanelViewModel).Returns(_source.Object);
        _mediator.SetupGet(value => value.InactiveFilesPanelViewModel).Returns(_target.Object);
    }

    [Fact]
    public async Task SwapPanelsAlsoSwapsViewModeAndSortOrder()
    {
        _source.SetupProperty(panel => panel.CurrentDirectory, "a");
        _target.SetupProperty(panel => panel.CurrentDirectory, "b");
        _source.SetupGet(panel => panel.ViewMode).Returns(PanelViewMode.Brief);
        _target.SetupGet(panel => panel.ViewMode).Returns(PanelViewMode.Full);
        var activeSorting = new Mock<IFileSystemNodesSortingViewModel>();
        activeSorting.SetupProperty(value => value.SortingColumn, SortingMode.Name);
        activeSorting.SetupGet(value => value.IsSortingByAscendingEnabled).Returns(true);
        var inactiveSorting = new Mock<IFileSystemNodesSortingViewModel>();
        inactiveSorting.SetupProperty(value => value.SortingColumn, SortingMode.Size);
        inactiveSorting.SetupGet(value => value.IsSortingByAscendingEnabled).Returns(true);
        var activeTab = new Mock<ITabViewModel>();
        activeTab.SetupGet(tab => tab.SortingViewModel).Returns(activeSorting.Object);
        var inactiveTab = new Mock<ITabViewModel>();
        inactiveTab.SetupGet(tab => tab.SortingViewModel).Returns(inactiveSorting.Object);
        var activeTabs = new Mock<ITabsListViewModel>();
        activeTabs.SetupGet(tabs => tabs.SelectedTab).Returns(activeTab.Object);
        var inactiveTabs = new Mock<ITabsListViewModel>();
        inactiveTabs.SetupGet(tabs => tabs.SelectedTab).Returns(inactiveTab.Object);
        _source.SetupGet(panel => panel.TabsListViewModel).Returns(activeTabs.Object);
        _target.SetupGet(panel => panel.TabsListViewModel).Returns(inactiveTabs.Object);

        await ExecuteAsync(MenuCommandIds.SwapPanels);

        Assert.Equal("b", _source.Object.CurrentDirectory);
        Assert.Equal("a", _target.Object.CurrentDirectory);
        _source.Verify(panel => panel.SetViewMode(PanelViewMode.Full, null), Times.Once);
        _target.Verify(panel => panel.SetViewMode(PanelViewMode.Brief, null), Times.Once);
        Assert.Equal(SortingMode.Size, activeSorting.Object.SortingColumn);
        Assert.Equal(SortingMode.Name, inactiveSorting.Object.SortingColumn);
    }

    [Fact]
    public void ApplicationSettingsPathIsResolvedFromTheRuntimeBaseDirectory()
    {
        var path = MenuViewModel.GetApplicationSettingsFilePath(AppContext.BaseDirectory);

        Assert.Equal(Path.Combine(AppContext.BaseDirectory, "appsettings.json"), path);
    }

    [Fact]
    public void SettingsFilePathTargetsTheApplicationConfigurationActuallyLoadedAtStartup()
    {
        Assert.Equal(Path.Combine("app", "appsettings.json"),
            MenuViewModel.GetApplicationSettingsFilePath("app"));
    }

    [Fact]
    public async Task MapNetworkDriveOpensIntegratedConnectionManager()
    {
        _dialogs.Setup(service => service.ShowDialogAsync(nameof(NetworkConnectionsDialogViewModel)))
            .Returns(Task.CompletedTask);

        await ExecuteAsync(MenuCommandIds.MapNetworkDrive);

        _dialogs.Verify(service => service.ShowDialogAsync(nameof(NetworkConnectionsDialogViewModel)), Times.Once);
    }

    [Fact]
    public async Task DisconnectNetworkDriveOpensFocusedDisconnectView()
    {
        _dialogs.Setup(service => service.ShowDialogAsync<NetworkConnectionsNavigationParameter>(
                nameof(NetworkConnectionsDialogViewModel), It.Is<NetworkConnectionsNavigationParameter>(parameter =>
                    parameter.DisconnectOnly)))
            .Returns(Task.CompletedTask);

        await ExecuteAsync(MenuCommandIds.UnmapNetworkDrive);

        _dialogs.Verify(service => service.ShowDialogAsync<NetworkConnectionsNavigationParameter>(
            nameof(NetworkConnectionsDialogViewModel), It.Is<NetworkConnectionsNavigationParameter>(parameter =>
                parameter.DisconnectOnly)), Times.Once);
    }

    [Theory]
    [InlineData(MenuCommandIds.ShareDirectory)]
    [InlineData(MenuCommandIds.UnshareDirectory)]
    public async Task ShareMenuCommandsOpenIntegratedManagerWithActiveDirectory(string commandId)
    {
        const string currentDirectory = @"C:\work\shared";
        _source.SetupGet(panel => panel.CurrentDirectory).Returns(currentDirectory);
        _dialogs.Setup(service => service.ShowDialogAsync<LocalSharesNavigationParameter>(
                nameof(LocalSharesDialogViewModel), It.Is<LocalSharesNavigationParameter>(parameter =>
                    parameter.CurrentDirectory == currentDirectory)))
            .Returns(Task.CompletedTask);

        await ExecuteAsync(commandId);

        _dialogs.Verify(service => service.ShowDialogAsync<LocalSharesNavigationParameter>(
            nameof(LocalSharesDialogViewModel), It.Is<LocalSharesNavigationParameter>(parameter =>
                parameter.CurrentDirectory == currentDirectory)), Times.Once);
    }

    [Fact]
    public async Task AssociateWindowsUsesNativeOpenWithDialogWhenSupported()
    {
        const string path = @"C:\files\unknown.ext";
        var fallback = new Mock<ICommand>();
        fallback.Setup(command => command.CanExecute(null)).Returns(true);
        var node = new Mock<IFileSystemNodeViewModel>();
        node.SetupGet(value => value.FullPath).Returns(path);
        node.SetupGet(value => value.OpenWithCommand).Returns(fallback.Object);
        _source.SetupGet(panel => panel.FocusedNode).Returns(node.Object);
        _shellOpenWith.Setup(service => service.TryShowOpenWith(path)).Returns(true);

        await ExecuteAsync(MenuCommandIds.AssociateWindows);

        _shellOpenWith.Verify(service => service.TryShowOpenWith(path), Times.Once);
        fallback.Verify(command => command.Execute(null), Times.Never);
    }

    [Fact]
    public async Task AssociateWindowsFallsBackToApplicationChooserWhenNativeDialogIsUnavailable()
    {
        const string path = "virtual-entry";
        var fallback = new Mock<ICommand>();
        fallback.Setup(command => command.CanExecute(null)).Returns(true);
        var node = new Mock<IFileSystemNodeViewModel>();
        node.SetupGet(value => value.FullPath).Returns(path);
        node.SetupGet(value => value.OpenWithCommand).Returns(fallback.Object);
        _source.SetupGet(panel => panel.FocusedNode).Returns(node.Object);
        _shellOpenWith.Setup(service => service.TryShowOpenWith(path)).Returns(false);

        await ExecuteAsync(MenuCommandIds.AssociateWindows);

        _shellOpenWith.Verify(service => service.TryShowOpenWith(path), Times.Once);
        fallback.Verify(command => command.Execute(null), Times.Once);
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

    [Fact]
    public async Task CombineFilesCanWriteToAUserSelectedDestination()
    {
        var directory = Directory.CreateTempSubdirectory("riker-combine-destination-");
        try
        {
            var prefix = Path.Combine(directory.FullName, "archive.bin");
            var destination = Path.Combine(directory.FullName, "restored", "restored.bin");
            Directory.CreateDirectory(Path.GetDirectoryName(destination)!);
            await File.WriteAllTextAsync(prefix + ".001", "first-");
            await File.WriteAllTextAsync(prefix + ".002", "second");
            _source.SetupGet(panel => panel.SelectedFileSystemNodes)
                .Returns(new List<IFileSystemNodeViewModel> {FileNode(prefix + ".001")});
            _systemDialogs.Setup(service => service.GetFileAsync(prefix)).ReturnsAsync(destination);
            _opening.Setup(service => service.Open(It.IsAny<string>()));

            await ExecuteAsync(MenuCommandIds.CombineFiles);

            Assert.Equal("first-second", await File.ReadAllTextAsync(destination));
            Assert.False(File.Exists(prefix));
        }
        finally
        {
            directory.Delete(true);
        }
    }

    [Fact]
    public async Task CombineFilesCancelLeavesPartsUntouched()
    {
        var directory = Directory.CreateTempSubdirectory("riker-combine-cancel-");
        try
        {
            var prefix = Path.Combine(directory.FullName, "archive.bin");
            await File.WriteAllTextAsync(prefix + ".001", "first");
            _source.SetupGet(panel => panel.SelectedFileSystemNodes)
                .Returns(new List<IFileSystemNodeViewModel> {FileNode(prefix + ".001")});
            _systemDialogs.Setup(service => service.GetFileAsync(prefix)).ReturnsAsync((string)null);

            await ExecuteAsync(MenuCommandIds.CombineFiles);

            Assert.False(File.Exists(prefix));
            Assert.Equal("first", await File.ReadAllTextAsync(prefix + ".001"));
        }
        finally
        {
            directory.Delete(true);
        }
    }

    [Fact]
    public async Task CombineFilesDoesNotOverwriteExistingSelectedDestination()
    {
        var directory = Directory.CreateTempSubdirectory("riker-combine-existing-");
        try
        {
            var prefix = Path.Combine(directory.FullName, "archive.bin");
            var existing = Path.Combine(directory.FullName, "restored.bin");
            await File.WriteAllTextAsync(prefix + ".001", "first");
            await File.WriteAllTextAsync(existing, "keep");
            _source.SetupGet(panel => panel.SelectedFileSystemNodes)
                .Returns(new List<IFileSystemNodeViewModel> {FileNode(prefix + ".001")});
            _systemDialogs.Setup(service => service.GetFileAsync(prefix)).ReturnsAsync(existing);
            _opening.Setup(service => service.Open(It.IsAny<string>()));

            await ExecuteAsync(MenuCommandIds.CombineFiles);

            Assert.Equal("keep", await File.ReadAllTextAsync(existing));
            Assert.False(File.Exists(prefix));
            Assert.Equal("first", await File.ReadAllTextAsync(prefix + ".001"));
        }
        finally
        {
            directory.Delete(true);
        }
    }

    [Fact]
    public async Task CombineFilesAcceptsAnyNumberedPartAsSelection()
    {
        var directory = Directory.CreateTempSubdirectory("riker-combine-any-");
        try
        {
            var prefix = Path.Combine(directory.FullName, "archive.bin");
            await File.WriteAllTextAsync(prefix + ".001", "a");
            await File.WriteAllTextAsync(prefix + ".002", "b");
            _source.SetupGet(panel => panel.SelectedFileSystemNodes)
                .Returns(new List<IFileSystemNodeViewModel> {FileNode(prefix + ".002")});
            _opening.Setup(service => service.Open(It.IsAny<string>()));

            await ExecuteAsync(MenuCommandIds.CombineFiles);

            Assert.Equal("ab", await File.ReadAllTextAsync(prefix));
        }
        finally
        {
            directory.Delete(true);
        }
    }

    [Fact]
    public async Task EncodeFileEncodesEverySelectedFile()
    {
        var directory = Directory.CreateTempSubdirectory("riker-encode-");
        try
        {
            var one = Path.Combine(directory.FullName, "one.bin");
            var two = Path.Combine(directory.FullName, "two.bin");
            var outputDirectory = Directory.CreateDirectory(Path.Combine(directory.FullName, "encoded")).FullName;
            await File.WriteAllBytesAsync(one, new byte[] {1, 2, 3});
            await File.WriteAllBytesAsync(two, new byte[] {4, 5, 6});
            _source.SetupGet(panel => panel.SelectedFileSystemNodes)
                .Returns(new List<IFileSystemNodeViewModel> {FileNode(one), FileNode(two)});
            _systemDialogs.Setup(service => service.GetFileAsync(Path.Combine(directory.FullName, "one.bin.uue")))
                .ReturnsAsync(Path.Combine(outputDirectory, "one-custom.uue"));
            _systemDialogs.Setup(service => service.GetFileAsync(Path.Combine(directory.FullName, "two.bin.uue")))
                .ReturnsAsync(Path.Combine(outputDirectory, "two-custom.uue"));
            Prompt("UUE");
            _opening.Setup(service => service.Open(It.IsAny<string>()));

            await ExecuteAsync(MenuCommandIds.EncodeFile);

            Assert.True(File.Exists(Path.Combine(outputDirectory, "one-custom.uue")));
            Assert.True(File.Exists(Path.Combine(outputDirectory, "two-custom.uue")));
            Assert.False(File.Exists(one + ".uue"));
        }
        finally
        {
            directory.Delete(true);
        }
    }

    [Fact]
    public async Task EncodeFileCancellationBeforeAllDestinationsAreSelectedCreatesNoOutputs()
    {
        var directory = Directory.CreateTempSubdirectory("riker-encode-cancel-");
        try
        {
            var one = Path.Combine(directory.FullName, "one.bin");
            var two = Path.Combine(directory.FullName, "two.bin");
            await File.WriteAllBytesAsync(one, new byte[] {1, 2, 3});
            await File.WriteAllBytesAsync(two, new byte[] {4, 5, 6});
            _source.SetupGet(panel => panel.SelectedFileSystemNodes)
                .Returns(new List<IFileSystemNodeViewModel> {FileNode(one), FileNode(two)});
            _systemDialogs.Setup(service => service.GetFileAsync(one + ".b64"))
                .ReturnsAsync(Path.Combine(directory.FullName, "custom-one.b64"));
            _systemDialogs.Setup(service => service.GetFileAsync(two + ".b64"))
                .ReturnsAsync(string.Empty);
            Prompt("MIME");

            await ExecuteAsync(MenuCommandIds.EncodeFile);

            Assert.False(File.Exists(Path.Combine(directory.FullName, "custom-one.b64")));
            Assert.False(File.Exists(one + ".b64"));
            Assert.False(File.Exists(two + ".b64"));
        }
        finally
        {
            directory.Delete(true);
        }
    }

    [Fact]
    public async Task DecodeFileJoinsMultipleSelectedUuePartsInSelectionOrder()
    {
        var directory = Directory.CreateTempSubdirectory("riker-decode-");
        try
        {
            var payload = Enumerable.Range(0, 200).Select(value => (byte) value).ToArray();
            var lines = LegacyTransferEncoding.EncodeUu(payload, "data.bin")
                .Split('\n', StringSplitOptions.RemoveEmptyEntries).ToArray();
            var half = lines.Length / 2;
            var first = Path.Combine(directory.FullName, "part1.txt");
            var second = Path.Combine(directory.FullName, "part2.txt");
            var outputDirectory = Directory.CreateDirectory(Path.Combine(directory.FullName, "decoded")).FullName;
            await File.WriteAllTextAsync(first, string.Join("\n", lines.Take(half)) + "\n");
            await File.WriteAllTextAsync(second, string.Join("\n", lines.Skip(half)) + "\n");
            _source.SetupGet(panel => panel.SelectedFileSystemNodes)
                .Returns(new List<IFileSystemNodeViewModel> {FileNode(first), FileNode(second)});
            _systemDialogs.Setup(service => service.GetFileAsync(Path.Combine(directory.FullName, "data.bin")))
                .ReturnsAsync(Path.Combine(outputDirectory, "renamed-data.bin"));
            Prompt("UUE");
            _opening.Setup(service => service.Open(It.IsAny<string>()));

            await ExecuteAsync(MenuCommandIds.DecodeFile);

            Assert.Equal(payload, await File.ReadAllBytesAsync(Path.Combine(outputDirectory, "renamed-data.bin")));
            Assert.False(File.Exists(Path.Combine(directory.FullName, "data.bin")));
        }
        finally
        {
            directory.Delete(true);
        }
    }

    [Fact]
    public void KeyboardShortcutHelpMatchesTheF1AndTabKeyBindings()
    {
        var shortcuts = new KeyboardShortcutsDialogViewModel().Shortcuts;

        Assert.Contains(new KeyboardShortcutItem("F1", "Open Help and project documentation"), shortcuts);
        Assert.Contains(new KeyboardShortcutItem("Ctrl+D1-D9 / Ctrl+NumPad1-9", "Switch to tab 1-9"), shortcuts);
        Assert.Contains(new KeyboardShortcutItem("Ctrl+D0 / Ctrl+NumPad0", "Switch to the last tab"), shortcuts);
    }

    [Theory]
    [InlineData(0, 0, true)]
    [InlineData(1, 0, false)]
    [InlineData(0, 2, true)]
    [InlineData(2, 2, true)]
    [InlineData(-2, 2, true)]
    [InlineData(3, 2, false)]
    [InlineData(3, 5, true)]
    [InlineData(3, 1, false)]
    public void TimestampComparisonUsesSelectedTolerance(int offsetSeconds, int toleranceSeconds, bool expected)
    {
        var baseline = new DateTime(2024, 1, 1, 12, 0, 0);

        Assert.Equal(expected, MenuViewModel.TimestampsMatch(
            baseline, baseline.AddSeconds(offsetSeconds), TimeSpan.FromSeconds(toleranceSeconds)));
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

    [Fact]
    public async Task SystemInformationReportIncludesApplicationRuntimePanelsAndVolumes()
    {
        _source.SetupGet(panel => panel.CurrentDirectory).Returns("active-directory");
        _target.SetupGet(panel => panel.CurrentDirectory).Returns("inactive-directory");
        string reportPath = null;
        _opening.Setup(service => service.Open(It.IsAny<string>()))
            .Callback<string>(path => reportPath = path);

        await ExecuteAsync(MenuCommandIds.SystemInformation);

        Assert.False(string.IsNullOrWhiteSpace(reportPath));
        try
        {
            var report = await File.ReadAllTextAsync(reportPath);
            Assert.Contains("RikerCommander system information", report);
            Assert.Contains("Runtime identifier:", report);
            Assert.Contains("Working set:", report);
            Assert.Contains("active-directory", report);
            Assert.Contains("inactive-directory", report);
            Assert.Contains("Volumes", report);
        }
        finally
        {
            File.Delete(reportPath);
        }
    }

    [Fact]
    public async Task EditCommentsUpdatesOnlySelectedEntryAndPreservesOtherDescriptions()
    {
        var root = Directory.CreateTempSubdirectory("riker-comments-");
        try
        {
            var filePath = Path.Combine(root.FullName, "selected file.txt");
            var descriptionPath = Path.Combine(root.FullName, "descript.ion");
            await File.WriteAllTextAsync(filePath, "file content");
            await File.WriteAllTextAsync(descriptionPath, "other.txt keep this\n\"selected file.txt\" old note\n");
            var file = new Mock<IFileViewModel>();
            file.SetupGet(node => node.FullPath).Returns(filePath);
            file.SetupGet(node => node.FullName).Returns("selected file.txt");
            file.SetupProperty(node => node.Comment, "old note");
            _source.SetupGet(panel => panel.SelectedFileSystemNodes)
                .Returns(new List<IFileSystemNodeViewModel> {file.Object});
            _dialogs.Setup(service => service.ShowDialogAsync<DirectoryCommentsDialogResult, DirectoryCommentsNavigationParameter>(
                    nameof(DirectoryCommentsDialogViewModel), It.Is<DirectoryCommentsNavigationParameter>(parameter =>
                        parameter.Entries.Count == 1 && parameter.Entries[0].Comment == "old note")))
                .ReturnsAsync(new DirectoryCommentsDialogResult(new[]
                {
                    new DirectoryCommentEntry(filePath, "selected file.txt", "new note")
                }));

            await ExecuteAsync(MenuCommandIds.EditComments);

            Assert.Contains("other.txt keep this", await File.ReadAllTextAsync(descriptionPath));
            Assert.Contains("\"selected file.txt\" new note", await File.ReadAllTextAsync(descriptionPath));
            Assert.DoesNotContain("old note", await File.ReadAllTextAsync(descriptionPath));
            Assert.Equal("new note", file.Object.Comment);
        }
        finally
        {
            root.Delete(true);
        }
    }

    [Fact]
    public async Task EditCommentsUpdatesMultipleSelectedEntriesInOneEditor()
    {
        var root = Directory.CreateTempSubdirectory("riker-comments-");
        try
        {
            var firstPath = Path.Combine(root.FullName, "first.txt");
            var secondPath = Path.Combine(root.FullName, "second.txt");
            var descriptionPath = Path.Combine(root.FullName, "descript.ion");
            await File.WriteAllTextAsync(firstPath, "first file");
            await File.WriteAllTextAsync(secondPath, "second file");
            await File.WriteAllTextAsync(descriptionPath, "keep.txt preserve this\nfirst.txt old first\nsecond.txt old second\n");
            var first = new Mock<IFileViewModel>();
            first.SetupGet(node => node.FullPath).Returns(firstPath);
            first.SetupGet(node => node.FullName).Returns("first.txt");
            first.SetupProperty(node => node.Comment, "old first");
            var second = new Mock<IFileViewModel>();
            second.SetupGet(node => node.FullPath).Returns(secondPath);
            second.SetupGet(node => node.FullName).Returns("second.txt");
            second.SetupProperty(node => node.Comment, "old second");
            _source.SetupGet(panel => panel.SelectedFileSystemNodes)
                .Returns(new List<IFileSystemNodeViewModel> {first.Object, second.Object});
            _dialogs.Setup(service => service.ShowDialogAsync<DirectoryCommentsDialogResult, DirectoryCommentsNavigationParameter>(
                    nameof(DirectoryCommentsDialogViewModel), It.Is<DirectoryCommentsNavigationParameter>(parameter =>
                        parameter.Entries.Count == 2 && parameter.Entries[0].Comment == "old first" &&
                        parameter.Entries[1].Comment == "old second")))
                .ReturnsAsync(new DirectoryCommentsDialogResult(new[]
                {
                    new DirectoryCommentEntry(firstPath, "first.txt", "new first"),
                    new DirectoryCommentEntry(secondPath, "second.txt", "new second")
                }));

            await ExecuteAsync(MenuCommandIds.EditComments);

            var saved = await File.ReadAllTextAsync(descriptionPath);
            Assert.Contains("keep.txt preserve this", saved);
            Assert.Contains("first.txt new first", saved);
            Assert.Contains("second.txt new second", saved);
            Assert.DoesNotContain("old first", saved);
            Assert.DoesNotContain("old second", saved);
            Assert.Equal("new first", first.Object.Comment);
            Assert.Equal("new second", second.Object.Comment);
        }
        finally
        {
            root.Delete(true);
        }
    }

    [Fact]
    public async Task EditCommentsCancelDoesNotWriteChanges()
    {
        var root = Directory.CreateTempSubdirectory("riker-comments-");
        try
        {
            var filePath = Path.Combine(root.FullName, "selected.txt");
            var descriptionPath = Path.Combine(root.FullName, "descript.ion");
            const string original = "selected.txt keep this\n";
            await File.WriteAllTextAsync(filePath, "file content");
            await File.WriteAllTextAsync(descriptionPath, original);
            var file = new Mock<IFileViewModel>();
            file.SetupGet(node => node.FullPath).Returns(filePath);
            file.SetupGet(node => node.FullName).Returns("selected.txt");
            file.SetupProperty(node => node.Comment, "keep this");
            _source.SetupGet(panel => panel.SelectedFileSystemNodes)
                .Returns(new List<IFileSystemNodeViewModel> {file.Object});
            _dialogs.Setup(service => service.ShowDialogAsync<DirectoryCommentsDialogResult, DirectoryCommentsNavigationParameter>(
                    nameof(DirectoryCommentsDialogViewModel), It.IsAny<DirectoryCommentsNavigationParameter>()))
                .ReturnsAsync((DirectoryCommentsDialogResult)null);

            await ExecuteAsync(MenuCommandIds.EditComments);

            Assert.Equal(original, await File.ReadAllTextAsync(descriptionPath));
            Assert.Equal("keep this", file.Object.Comment);
        }
        finally
        {
            root.Delete(true);
        }
    }

    [Fact]
    public async Task SplitFileAcceptsByteUnitsAndWritesContiguousPartsWithoutOverwriting()
    {
        var directory = Directory.CreateTempSubdirectory("riker-split-");
        try
        {
            var sourcePath = Path.Combine(directory.FullName, "payload.bin");
            await File.WriteAllBytesAsync(sourcePath, new byte[] {1, 2, 3, 4, 5});
            _source.SetupGet(panel => panel.SelectedFileSystemNodes)
                .Returns(new List<IFileSystemNodeViewModel> {FileNode(sourcePath)});
            Prompt("2 B");
            string reportPath = null;
            _opening.Setup(service => service.Open(It.IsAny<string>()))
                .Callback<string>(path => reportPath = path);

            await ExecuteAsync(MenuCommandIds.SplitFile);

            Assert.Equal(new byte[] {1, 2}, await File.ReadAllBytesAsync(sourcePath + ".001"));
            Assert.Equal(new byte[] {3, 4}, await File.ReadAllBytesAsync(sourcePath + ".002"));
            Assert.Equal(new byte[] {5}, await File.ReadAllBytesAsync(sourcePath + ".003"));
            Assert.NotNull(reportPath);
        }
        finally
        {
            directory.Delete(true);
        }
    }

    [Theory]
    [InlineData("a.txt", "begin-base64 644 a\nQQ==\n====", "MIME")]
    [InlineData("a.txt", "begin 644 a\nM1234\n`\nend", "UUE")]
    [InlineData("a.txt", "begin 644 a\nh1234\n+\nend", "XXE")]
    [InlineData("a.txt", "(This file must be converted with BinHex 4.0)\n:abc:", "BINHEX")]
    [InlineData("a.uue", "no markers", "UUE")]
    [InlineData("a.dat", "QQ==", "MIME")]
    public void TransferFormatIsDetectedFromContentBeforeExtension(string path, string text, string expected) =>
        Assert.Equal(expected, MenuViewModel.DetectTransferFormat(path, text));

    [Fact]
    public void UserCommandPlaceholdersIncludeTargetDirectoryAndQuotedSelection()
    {
        var sep = Path.DirectorySeparatorChar;
        var result = MenuViewModel.ExpandUserCommandPlaceholders("cp %L %T", "src", null, "dst",
            new[] {"a b", "c"});

        Assert.Equal($"cp \"a b\" \"c\" dst{sep}", result);
    }

    [Fact]
    public async Task SplitFileWritesPartsToTheSelectedOutputBasePath()
    {
        var directory = Directory.CreateTempSubdirectory("riker-split-destination-");
        try
        {
            var source = Path.Combine(directory.FullName, "original.bin");
            var outputBase = Path.Combine(directory.FullName, "delivery", "package.bin");
            var outputDirectory = Directory.CreateDirectory(Path.GetDirectoryName(outputBase)!).FullName;
            await File.WriteAllBytesAsync(source, new byte[] {1, 2, 3, 4, 5});
            _source.SetupGet(panel => panel.SelectedFileSystemNodes)
                .Returns(new List<IFileSystemNodeViewModel> {FileNode(source)});
            _systemDialogs.Setup(service => service.GetFileAsync(source)).ReturnsAsync(outputBase);
            Prompt("2 B");
            _opening.Setup(service => service.Open(It.IsAny<string>()));

            await ExecuteAsync(MenuCommandIds.SplitFile);

            Assert.Equal(new byte[] {1, 2}, await File.ReadAllBytesAsync(outputBase + ".001"));
            Assert.Equal(new byte[] {3, 4}, await File.ReadAllBytesAsync(outputBase + ".002"));
            Assert.Equal(new byte[] {5}, await File.ReadAllBytesAsync(outputBase + ".003"));
            Assert.True(File.Exists(outputBase + ".crc"));
            Assert.False(File.Exists(source + ".001"));
        }
        finally
        {
            directory.Delete(true);
        }
    }

    [Fact]
    public async Task SplitFileAutoSizesPartsToTargetDriveFreeSpace()
    {
        var directory = Directory.CreateTempSubdirectory("riker-split-auto-");
        try
        {
            var sourcePath = Path.Combine(directory.FullName, "payload.bin");
            await File.WriteAllBytesAsync(sourcePath, new byte[] {1, 2, 3, 4, 5});
            _source.SetupGet(panel => panel.SelectedFileSystemNodes)
                .Returns(new List<IFileSystemNodeViewModel> {FileNode(sourcePath)});
            _target.SetupGet(panel => panel.CurrentDirectory).Returns(directory.FullName);
            Prompt("auto");
            _opening.Setup(service => service.Open(It.IsAny<string>()));

            await ExecuteAsync(MenuCommandIds.SplitFile);

            Assert.Equal(new byte[] {1, 2, 3, 4, 5}, await File.ReadAllBytesAsync(sourcePath + ".001"));
            Assert.False(File.Exists(sourcePath + ".002"));
        }
        finally
        {
            directory.Delete(true);
        }
    }

    [Fact]
    public async Task SplitFileAcceptsCompactKilobyteUnits()
    {
        var directory = Directory.CreateTempSubdirectory("riker-split-kilo-");
        try
        {
            var sourcePath = Path.Combine(directory.FullName, "payload.bin");
            await File.WriteAllBytesAsync(sourcePath, Enumerable.Range(0, 1025).Select(value => (byte) value).ToArray());
            _source.SetupGet(panel => panel.SelectedFileSystemNodes)
                .Returns(new List<IFileSystemNodeViewModel> {FileNode(sourcePath)});
            Prompt("1 K");
            _opening.Setup(service => service.Open(It.IsAny<string>()));

            await ExecuteAsync(MenuCommandIds.SplitFile);

            Assert.Equal(1024, new FileInfo(sourcePath + ".001").Length);
            Assert.Equal(1, new FileInfo(sourcePath + ".002").Length);
        }
        finally
        {
            directory.Delete(true);
        }
    }

    [Theory]
    [InlineData("zip100")]
    [InlineData("cd650")]
    [InlineData("cd700")]
    public async Task SplitFileAcceptsMediaSizePresets(string preset)
    {
        var directory = Directory.CreateTempSubdirectory("riker-split-preset-");
        try
        {
            var sourcePath = Path.Combine(directory.FullName, "payload.bin");
            await File.WriteAllBytesAsync(sourcePath, new byte[] {1, 2, 3});
            _source.SetupGet(panel => panel.SelectedFileSystemNodes)
                .Returns(new List<IFileSystemNodeViewModel> {FileNode(sourcePath)});
            Prompt(preset);
            _opening.Setup(service => service.Open(It.IsAny<string>()));

            await ExecuteAsync(MenuCommandIds.SplitFile);

            Assert.Equal(new byte[] {1, 2, 3}, await File.ReadAllBytesAsync(sourcePath + ".001"));
            Assert.False(File.Exists(sourcePath + ".002"));
        }
        finally
        {
            directory.Delete(true);
        }
    }

    [Fact]
    public async Task SplitFileFloppyPresetUsesOnePointFortyFourMebibytes()
    {
        var directory = Directory.CreateTempSubdirectory("riker-split-floppy-");
        try
        {
            var sourcePath = Path.Combine(directory.FullName, "payload.bin");
            await using (var source = new FileStream(sourcePath, FileMode.CreateNew))
            {
                source.SetLength(1_474_561);
            }
            _source.SetupGet(panel => panel.SelectedFileSystemNodes)
                .Returns(new List<IFileSystemNodeViewModel> {FileNode(sourcePath)});
            Prompt("FlOpPy");
            _opening.Setup(service => service.Open(It.IsAny<string>()));

            await ExecuteAsync(MenuCommandIds.SplitFile);

            Assert.Equal(1_474_560, new FileInfo(sourcePath + ".001").Length);
            Assert.Equal(1, new FileInfo(sourcePath + ".002").Length);
        }
        finally
        {
            directory.Delete(true);
        }
    }

    [Fact]
    public async Task SplitFileDoesNotOverwriteExistingCrcMetadata()
    {
        var directory = Directory.CreateTempSubdirectory("riker-split-crc-collision-");
        try
        {
            var sourcePath = Path.Combine(directory.FullName, "payload.bin");
            await File.WriteAllBytesAsync(sourcePath, new byte[] {1, 2, 3});
            await File.WriteAllTextAsync(sourcePath + ".crc", "keep me");
            _source.SetupGet(panel => panel.SelectedFileSystemNodes)
                .Returns(new List<IFileSystemNodeViewModel> {FileNode(sourcePath)});
            Prompt("2 B");
            _opening.Setup(service => service.Open(It.IsAny<string>()));

            await ExecuteAsync(MenuCommandIds.SplitFile);

            Assert.Equal("keep me", await File.ReadAllTextAsync(sourcePath + ".crc"));
            Assert.False(File.Exists(sourcePath + ".001"));
        }
        finally
        {
            directory.Delete(true);
        }
    }

    [Fact]
    public async Task SplitFileDoesNotOverwriteExistingNumberedParts()
    {
        var directory = Directory.CreateTempSubdirectory("riker-split-collision-");
        try
        {
            var sourcePath = Path.Combine(directory.FullName, "payload.bin");
            var existingPart = sourcePath + ".001";
            await File.WriteAllTextAsync(sourcePath, "new source data");
            await File.WriteAllTextAsync(existingPart, "preserve existing part");
            _source.SetupGet(panel => panel.SelectedFileSystemNodes)
                .Returns(new List<IFileSystemNodeViewModel> {FileNode(sourcePath)});
            Prompt("1 B");
            string reportPath = null;
            _opening.Setup(service => service.Open(It.IsAny<string>()))
                .Callback<string>(path => reportPath = path);

            await ExecuteAsync(MenuCommandIds.SplitFile);

            Assert.Equal("preserve existing part", await File.ReadAllTextAsync(existingPart));
            Assert.NotNull(reportPath);
            Assert.Contains("numbered output parts or CRC metadata already exist", await File.ReadAllTextAsync(reportPath));
        }
        finally
        {
            directory.Delete(true);
        }
    }

    [Fact]
    public async Task ChangeAttributesOpensBatchEditorForSelectedNodes()
    {
        var firstPath = Path.Combine("current", "first.txt");
        var secondPath = Path.Combine("current", "second.txt");
        var selected = new List<IFileSystemNodeViewModel> {FileNode(firstPath), FileNode(secondPath)};
        _source.SetupGet(panel => panel.SelectedFileSystemNodes).Returns(selected);
        _dialogs.Setup(service => service.ShowDialogAsync<ChangeAttributesDialogResult, ChangeAttributesNavigationParameter>(
                nameof(ChangeAttributesDialogViewModel), It.Is<ChangeAttributesNavigationParameter>(parameter =>
                    parameter.Paths.SequenceEqual(new[] {firstPath, secondPath}))))
            .ReturnsAsync(new ChangeAttributesDialogResult("OK", 2));
        _opening.Setup(service => service.Open(It.IsAny<string>()));

        await ExecuteAsync(MenuCommandIds.ChangeAttributes);

        _dialogs.Verify(service => service.ShowDialogAsync<ChangeAttributesDialogResult, ChangeAttributesNavigationParameter>(
            nameof(ChangeAttributesDialogViewModel), It.Is<ChangeAttributesNavigationParameter>(parameter =>
                parameter.Paths.SequenceEqual(new[] {firstPath, secondPath}))), Times.Once);
        _opening.Verify(service => service.Open(It.IsAny<string>()), Times.Once);
    }

    [Fact]
    public async Task CombineFilesReportsGapsWithoutPublishingTruncatedOutput()
    {
        var directory = Directory.CreateTempSubdirectory("riker-combine-gap-");
        try
        {
            var prefix = Path.Combine(directory.FullName, "archive.bin");
            var firstPart = prefix + ".001";
            await File.WriteAllTextAsync(firstPart, "first");
            await File.WriteAllTextAsync(prefix + ".003", "third");
            _source.SetupGet(panel => panel.SelectedFileSystemNodes)
                .Returns(new List<IFileSystemNodeViewModel> {FileNode(firstPart)});
            string reportPath = null;
            _opening.Setup(service => service.Open(It.IsAny<string>()))
                .Callback<string>(path => reportPath = path);

            await ExecuteAsync(MenuCommandIds.CombineFiles);

            Assert.False(File.Exists(prefix));
            Assert.NotNull(reportPath);
            Assert.Contains("part 002 is missing", await File.ReadAllTextAsync(reportPath));
        }
        finally
        {
            directory.Delete(true);
        }
    }

    [Fact]
    public async Task CombineFilesStagesContiguousPartsIntoTheOutput()
    {
        var directory = Directory.CreateTempSubdirectory("riker-combine-success-");
        try
        {
            var prefix = Path.Combine(directory.FullName, "archive.bin");
            var firstPart = prefix + ".001";
            await File.WriteAllTextAsync(firstPart, "first-");
            await File.WriteAllTextAsync(prefix + ".002", "second");
            _source.SetupGet(panel => panel.SelectedFileSystemNodes)
                .Returns(new List<IFileSystemNodeViewModel> {FileNode(firstPart)});
            string reportPath = null;
            _opening.Setup(service => service.Open(It.IsAny<string>()))
                .Callback<string>(path => reportPath = path);

            await ExecuteAsync(MenuCommandIds.CombineFiles);

            Assert.Equal("first-second", await File.ReadAllTextAsync(prefix));
            Assert.NotNull(reportPath);
            Assert.Contains("Combined 2 parts", await File.ReadAllTextAsync(reportPath));
        }
        finally
        {
            directory.Delete(true);
        }
    }

    [Fact]
    public async Task SplitCrcCalculationMatchesStandardCrc32Vector()
    {
        var path = Path.Combine(Path.GetTempPath(), $"riker-crc-vector-{Guid.NewGuid():N}.txt");
        try
        {
            await File.WriteAllTextAsync(path, "abc");

            Assert.Equal(0x352441C2u, await SplitCrcInfo.ComputeCrc32Async(path));
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public async Task SplitFileWritesCrcCompanionAndCombineVerifiesIt()
    {
        var directory = Directory.CreateTempSubdirectory("riker-crc-");
        try
        {
            var sourcePath = Path.Combine(directory.FullName, "payload.bin");
            var content = new byte[] {1, 2, 3, 4, 5};
            await File.WriteAllBytesAsync(sourcePath, content);
            _source.SetupGet(panel => panel.SelectedFileSystemNodes)
                .Returns(new List<IFileSystemNodeViewModel> {FileNode(sourcePath)});
            Prompt("2 B");
            _opening.Setup(service => service.Open(It.IsAny<string>()));
            await ExecuteAsync(MenuCommandIds.SplitFile);

            Assert.True(SplitCrcInfo.TryParse(await File.ReadAllTextAsync(sourcePath + ".crc"), out var info));
            Assert.Equal(5, info.Size);
            Assert.Equal(await SplitCrcInfo.ComputeCrc32Async(sourcePath), info.Crc32);

            File.Delete(sourcePath);
            _source.SetupGet(panel => panel.SelectedFileSystemNodes)
                .Returns(new List<IFileSystemNodeViewModel> {FileNode(sourcePath + ".001")});
            await ExecuteAsync(MenuCommandIds.CombineFiles);
            Assert.Equal(content, await File.ReadAllBytesAsync(sourcePath));
        }
        finally
        {
            directory.Delete(true);
        }
    }

    [Theory]
    [InlineData("filename=archive.bin\nsize=3\ncrc32=NOT-CRC\n", "malformed")]
    [InlineData("filename=other.bin\nsize=3\ncrc32=352441C2\n", "does not match")]
    [InlineData("filename=archive.bin\nsize=3\ncrc32=352441C2\nparts=2\n", "does not match")]
    public async Task CombineFilesRejectsInvalidOrMismatchedCrcMetadata(string metadata, string expectedMessage)
    {
        var directory = Directory.CreateTempSubdirectory("riker-crc-invalid-");
        try
        {
            var prefix = Path.Combine(directory.FullName, "archive.bin");
            await File.WriteAllTextAsync(prefix + ".001", "abc");
            await File.WriteAllTextAsync(prefix + ".crc", metadata);
            _source.SetupGet(panel => panel.SelectedFileSystemNodes)
                .Returns(new List<IFileSystemNodeViewModel> {FileNode(prefix + ".001")});
            string reportPath = null;
            _opening.Setup(service => service.Open(It.IsAny<string>())).Callback<string>(path => reportPath = path);

            await ExecuteAsync(MenuCommandIds.CombineFiles);

            Assert.False(File.Exists(prefix));
            Assert.Contains(expectedMessage, await File.ReadAllTextAsync(reportPath));
        }
        finally
        {
            directory.Delete(true);
        }
    }

    [Fact]
    public async Task CombineFilesRejectsOutputThatFailsCrcVerification()
    {
        var directory = Directory.CreateTempSubdirectory("riker-crc-bad-");
        try
        {
            var prefix = Path.Combine(directory.FullName, "archive.bin");
            await File.WriteAllTextAsync(prefix + ".001", "abc");
            await File.WriteAllTextAsync(prefix + ".crc", "filename=archive.bin\nsize=3\ncrc32=00000001\n");
            _source.SetupGet(panel => panel.SelectedFileSystemNodes)
                .Returns(new List<IFileSystemNodeViewModel> {FileNode(prefix + ".001")});
            string reportPath = null;
            _opening.Setup(service => service.Open(It.IsAny<string>()))
                .Callback<string>(path => reportPath = path);

            await ExecuteAsync(MenuCommandIds.CombineFiles);

            Assert.False(File.Exists(prefix));
            Assert.Contains("failed verification", await File.ReadAllTextAsync(reportPath));
        }
        finally
        {
            directory.Delete(true);
        }
    }

    [Theory]
    [InlineData("echo %P|%N|%S|%%|%PATH%", @"C:\d", @"C:\d\a.txt", @"echo C:\d\|a.txt|C:\d\a.txt|%|%PATH%")]
    [InlineData("run %N", "", null, "run ")]
    public void UserCommandPlaceholdersAreExpanded(string command, string directory, string selected, string expected)
    {
        if (!OperatingSystem.IsWindows())
        {
            expected = expected.Replace('\\', Path.DirectorySeparatorChar);
            directory = directory.Replace('\\', Path.DirectorySeparatorChar);
            selected = selected?.Replace('\\', Path.DirectorySeparatorChar);
            command = command.Replace('\\', Path.DirectorySeparatorChar);
            expected = expected.Replace("C:", "C:");
        }

        Assert.Equal(expected, MenuViewModel.ExpandUserCommandPlaceholders(command, directory, selected));
    }

    [Theory]
    [InlineData(MenuCommandIds.CreateChecksums, false)]
    [InlineData(MenuCommandIds.VerifyChecksums, true)]
    public async Task ChecksumMenuRoutesOpenCorrectModeForSelectedFiles(string route, bool verificationMode)
    {
        var files = new List<IFileSystemNodeViewModel>
        {
            FileNode(Path.Combine("current", "checksums.sfv")),
            FileNode(Path.Combine("current", "checksums.sha256"))
        };
        _source.SetupGet(panel => panel.CurrentDirectory).Returns("current");
        _source.SetupGet(panel => panel.SelectedFileSystemNodes).Returns(files);
        _dialogs.Setup(service => service.ShowDialogAsync<ChecksumNavigationParameter>(
                nameof(ChecksumDialogViewModel), It.Is<ChecksumNavigationParameter>(parameter =>
                    parameter.VerificationMode == verificationMode &&
                    parameter.CurrentDirectory == "current" &&
                    parameter.SelectedFiles.SequenceEqual(files.Select(file => file.FullPath)))) )
            .Returns(Task.CompletedTask);

        await ExecuteAsync(route);

        _dialogs.Verify(service => service.ShowDialogAsync<ChecksumNavigationParameter>(
            nameof(ChecksumDialogViewModel), It.Is<ChecksumNavigationParameter>(parameter =>
                parameter.VerificationMode == verificationMode && parameter.SelectedFiles.Count == 2)), Times.Once);
    }

    [Fact]
    public async Task CreateChecksumsPassesSelectedDirectoryToChecksumDialog()
    {
        var root = Directory.CreateTempSubdirectory("riker-checksum-menu-");
        try
        {
            var folder = new Mock<IDirectoryViewModel>();
            folder.SetupGet(node => node.FullPath).Returns(root.FullName);
            folder.SetupGet(node => node.IsParentDirectory).Returns(false);
            _source.SetupGet(panel => panel.CurrentDirectory).Returns(root.FullName);
            _source.SetupGet(panel => panel.SelectedFileSystemNodes)
                .Returns(new List<IFileSystemNodeViewModel> {folder.Object});
            _dialogs.Setup(service => service.ShowDialogAsync<ChecksumNavigationParameter>(
                    nameof(ChecksumDialogViewModel), It.Is<ChecksumNavigationParameter>(parameter =>
                        !parameter.VerificationMode &&
                        parameter.CurrentDirectory == root.FullName &&
                        parameter.SelectedFiles.SequenceEqual(new[] {root.FullName}))))
                .Returns(Task.CompletedTask);

            await ExecuteAsync(MenuCommandIds.CreateChecksums);

            _dialogs.Verify(service => service.ShowDialogAsync<ChecksumNavigationParameter>(
                nameof(ChecksumDialogViewModel), It.Is<ChecksumNavigationParameter>(parameter =>
                    parameter.SelectedFiles.SequenceEqual(new[] {root.FullName}))), Times.Once);
        }
        finally
        {
            root.Delete(true);
        }
    }

    [Fact]
    public async Task EditCommentsRemovesSelectedCommentWhenPromptIsBlank()
    {
        var root = Directory.CreateTempSubdirectory("riker-comments-");
        try
        {
            var filePath = Path.Combine(root.FullName, "selected.txt");
            var descriptionPath = Path.Combine(root.FullName, "descript.ion");
            await File.WriteAllTextAsync(filePath, "file content");
            await File.WriteAllTextAsync(descriptionPath, "other.txt keep this\nselected.txt remove this\n");
            var file = new Mock<IFileViewModel>();
            file.SetupGet(node => node.FullPath).Returns(filePath);
            file.SetupGet(node => node.FullName).Returns("selected.txt");
            file.SetupProperty(node => node.Comment, "remove this");
            _source.SetupGet(panel => panel.SelectedFileSystemNodes)
                .Returns(new List<IFileSystemNodeViewModel> {file.Object});
            _dialogs.Setup(service => service.ShowDialogAsync<DirectoryCommentsDialogResult, DirectoryCommentsNavigationParameter>(
                    nameof(DirectoryCommentsDialogViewModel), It.Is<DirectoryCommentsNavigationParameter>(parameter =>
                        parameter.Entries.Count == 1 && parameter.Entries[0].Comment == "remove this")))
                .ReturnsAsync(new DirectoryCommentsDialogResult(new[]
                {
                    new DirectoryCommentEntry(filePath, "selected.txt", string.Empty)
                }));

            await ExecuteAsync(MenuCommandIds.EditComments);

            var saved = await File.ReadAllTextAsync(descriptionPath);
            Assert.Contains("other.txt keep this", saved);
            Assert.DoesNotContain("selected.txt", saved);
            Assert.Equal(string.Empty, file.Object.Comment);
        }
        finally
        {
            root.Delete(true);
        }
    }

    [Fact]
    public async Task ShowOccupiedSpaceDisplaysCompleteDirectorySizesInFullPanelView()
    {
        var root = Directory.CreateTempSubdirectory("riker-occupied-panel-");
        try
        {
            var folderPath = Directory.CreateDirectory(Path.Combine(root.FullName, "folder")).FullName;
            await File.WriteAllBytesAsync(Path.Combine(folderPath, "data.bin"), new byte[17]);
            var folder = new Mock<IDirectoryViewModel>();
            folder.SetupGet(node => node.FullPath).Returns(folderPath);
            folder.SetupGet(node => node.IsParentDirectory).Returns(false);
            long? calculatedSize = null;
            folder.Setup(node => node.SetCalculatedSize(It.IsAny<long?>()))
                .Callback<long?>(size => calculatedSize = size);
            var parent = new Mock<IDirectoryViewModel>();
            parent.SetupGet(node => node.FullPath).Returns(root.FullName);
            parent.SetupGet(node => node.IsParentDirectory).Returns(true);
            _source.SetupGet(panel => panel.CurrentDirectory).Returns(root.FullName);
            _source.SetupGet(panel => panel.FileSystemNodes)
                .Returns(new IFileSystemNodeViewModel[] {folder.Object, parent.Object});

            await ExecuteAsync(MenuCommandIds.ShowOccupiedSpace);

            Assert.Equal(17, calculatedSize);
            _source.Verify(panel => panel.SetViewMode(PanelViewMode.Full, null), Times.Once);
            _opening.Verify(service => service.Open(It.IsAny<string>()), Times.Never);
        }
        finally
        {
            root.Delete(true);
        }
    }

    private void Prompt(string text) => _dialogs.Setup(service =>
            service.ShowDialogAsync<TextInputDialogResult, TextInputNavigationParameter>(
                nameof(TextInputDialogViewModel), It.IsAny<TextInputNavigationParameter>()))
        .ReturnsAsync(text is null ? null : new TextInputDialogResult(text));

    private MenuViewModel CreateMenu() => new(Mock.Of<IApplicationCloser>(), _dialogs.Object, _mediator.Object,
        null, _clipboard.Object, _systemDialogs.Object, _opening.Object, null, null, null,
        pathService: _paths.Object, operationsService: _operations.Object,
        shellOpenWithService: _shellOpenWith.Object);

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
