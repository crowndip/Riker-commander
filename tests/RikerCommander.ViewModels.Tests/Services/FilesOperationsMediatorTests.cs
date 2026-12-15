using System;
using System.Net;
using RikerCommander.Services.Abstractions;
using RikerCommander.Services.Abstractions.Models.EventArgs;
using RikerCommander.ViewModels.Implementations.MainWindow;
using RikerCommander.ViewModels.Interfaces.MainWindow.FilePanels;
using RikerCommander.ViewModels.Services.Implementations;
using RikerCommander.ViewModels.Services.Interfaces;
using Moq;
using Xunit;

namespace RikerCommander.ViewModels.Tests.Services;

public class FilesOperationsMediatorTests
{
    private const string Directory = "Dir";
    private const string NewDirectory = "NewDir";

    [Fact]
    public void TestRegister()
    {
        var activeFilesPanelViewModelMock = new Mock<IFilesPanelViewModel>();
        activeFilesPanelViewModelMock
            .SetupGet(m => m.CurrentDirectory)
            .Returns(Directory);
        var inactiveFilesPanelViewModelMock = new Mock<IFilesPanelViewModel>();
        inactiveFilesPanelViewModelMock
            .SetupGet(m => m.CurrentDirectory)
            .Returns(NewDirectory);
        var directoryServiceMock = new Mock<IDirectoryService>();
        directoryServiceMock
            .SetupSet(m => m.SelectedDirectory = Directory)
            .Verifiable();
        var mediator = new FilesOperationsMediator(directoryServiceMock.Object);
        var isCallbackCalled = false;
        mediator.ActiveFilesPanelChanged += (sender, args) => isCallbackCalled = true;
        mediator.Register(activeFilesPanelViewModelMock.Object, inactiveFilesPanelViewModelMock.Object);

        Assert.True(isCallbackCalled);
        Assert.Equal(activeFilesPanelViewModelMock.Object, mediator.ActiveFilesPanelViewModel);
        Assert.Equal(inactiveFilesPanelViewModelMock.Object, mediator.InactiveFilesPanelViewModel);
        Assert.Equal(NewDirectory, mediator.OutputDirectory);
        directoryServiceMock
            .VerifySet(m => m.SelectedDirectory = Directory, Times.Once);
    }

    [Fact]
    public void TestDirectoryServiceDirectoryChangedNoModels()
    {
        var directoryServiceMock = new Mock<IDirectoryService>();
        var mediator = new FilesOperationsMediator(directoryServiceMock.Object);
        var args = new SelectedDirectoryChangedEventArgs(Directory);
        directoryServiceMock
            .Raise(m => m.SelectedDirectoryChanged += null, args);

        Assert.Null(mediator.ActiveFilesPanelViewModel);
        Assert.Null(mediator.InactiveFilesPanelViewModel);
    }

    [Fact]
    public void TestDirectoryServiceDirectoryChanged()
    {
        var activeFilesPanelViewModelMock = new Mock<IFilesPanelViewModel>();
        activeFilesPanelViewModelMock
            .SetupSet(m => m.CurrentDirectory = Directory)
            .Verifiable();
        var inactiveFilesPanelViewModelMock = new Mock<IFilesPanelViewModel>();
        var directoryServiceMock = new Mock<IDirectoryService>();
        var mediator = new FilesOperationsMediator(directoryServiceMock.Object);
        mediator.Register(activeFilesPanelViewModelMock.Object, inactiveFilesPanelViewModelMock.Object);

        var args = new SelectedDirectoryChangedEventArgs(Directory);
        directoryServiceMock
            .Raise(m => m.SelectedDirectoryChanged += null, args);

        activeFilesPanelViewModelMock
            .VerifySet(m => m.CurrentDirectory = Directory, Times.Once);
    }

    [Fact]
    public void TestFilesPanelViewModelDirectoryChanged()
    {
        var activeFilesPanelViewModelMock = new Mock<IFilesPanelViewModel>();
        activeFilesPanelViewModelMock
            .SetupGet(m => m.CurrentDirectory)
            .Returns(Directory);
        var inactiveFilesPanelViewModelMock = new Mock<IFilesPanelViewModel>();
        var directoryServiceMock = new Mock<IDirectoryService>();
        directoryServiceMock
            .SetupSet(m => m.SelectedDirectory = NewDirectory)
            .Verifiable();
        var mediator = new FilesOperationsMediator(directoryServiceMock.Object);
        mediator.Register(activeFilesPanelViewModelMock.Object, inactiveFilesPanelViewModelMock.Object);

        activeFilesPanelViewModelMock
            .SetupGet(m => m.CurrentDirectory)
            .Returns(NewDirectory);
        activeFilesPanelViewModelMock.Raise(m => m.CurrentDirectoryChanged += null, EventArgs.Empty);

        directoryServiceMock
            .VerifySet(m => m.SelectedDirectory = NewDirectory, Times.Once);
    }

    [Fact]
    public void InactiveNavigationCompletionDoesNotRetargetTheActiveDirectory()
    {
        var active = new Mock<IFilesPanelViewModel>();
        var inactive = new Mock<IFilesPanelViewModel>();
        active.SetupGet(panel => panel.CurrentDirectory).Returns(Directory);
        inactive.SetupGet(panel => panel.CurrentDirectory).Returns(NewDirectory);
        var directories = new Mock<IDirectoryService>();
        directories.SetupProperty(service => service.SelectedDirectory);
        var mediator = new FilesOperationsMediator(directories.Object);
        mediator.Register(active.Object, inactive.Object);

        inactive.Raise(panel => panel.CurrentDirectoryChanged += null, EventArgs.Empty);

        Assert.Equal(Directory, directories.Object.SelectedDirectory);
        Assert.Same(active.Object, mediator.ActiveFilesPanelViewModel);
        Assert.Equal(NewDirectory, mediator.OutputDirectory);
        directories.VerifySet(service => service.SelectedDirectory = NewDirectory, Times.Never());
        active.VerifySet(panel => panel.CurrentDirectory = NewDirectory, Times.Never());
    }

    [Fact]
    public void TestFilesPanelViewModelActivation()
    {
        var activeFilesPanelViewModelMock = new Mock<IFilesPanelViewModel>();
        activeFilesPanelViewModelMock
            .SetupGet(m => m.CurrentDirectory)
            .Returns(Directory);
        var inactiveFilesPanelViewModelMock = new Mock<IFilesPanelViewModel>();
        inactiveFilesPanelViewModelMock
            .SetupGet(m => m.CurrentDirectory)
            .Returns(NewDirectory);
        var directoryServiceMock = new Mock<IDirectoryService>();
        directoryServiceMock
            .SetupSet(m => m.SelectedDirectory = NewDirectory)
            .Verifiable();
        var mediator = new FilesOperationsMediator(directoryServiceMock.Object);
        mediator.Register(activeFilesPanelViewModelMock.Object, inactiveFilesPanelViewModelMock.Object);

        var isCallbackCalled = false;
        mediator.ActiveFilesPanelChanged += (sender, args) => isCallbackCalled = true;
        inactiveFilesPanelViewModelMock
            .Raise(m => m.Activated += null, EventArgs.Empty);

        Assert.True(isCallbackCalled);
        Assert.Equal(inactiveFilesPanelViewModelMock.Object, mediator.ActiveFilesPanelViewModel);
        Assert.Equal(activeFilesPanelViewModelMock.Object, mediator.InactiveFilesPanelViewModel);
        directoryServiceMock
            .VerifySet(m => m.SelectedDirectory = NewDirectory, Times.Once);
    }

    [Fact]
    public void TestToggleQuickView()
    {
        var directoryServiceMock = new Mock<IDirectoryService>();
        var mediator = new FilesOperationsMediator(directoryServiceMock.Object);
        var callbackCount = 0;
        mediator.QuickViewChanged += (_, _) => callbackCount++;

        mediator.ToggleQuickView();
        Assert.True(mediator.IsQuickViewEnabled);

        mediator.ToggleQuickView();
        Assert.False(mediator.IsQuickViewEnabled);
        Assert.Equal(2, callbackCount);
    }

    [Fact]
    public void TestToggleTransferManager()
    {
        var directoryServiceMock = new Mock<IDirectoryService>();
        var mediator = new FilesOperationsMediator(directoryServiceMock.Object);
        var callbackCount = 0;
        mediator.PanelLayoutChanged += (_, _) => callbackCount++;

        mediator.ToggleTransferManager();
        Assert.True(mediator.IsTransferManagerVisible);

        mediator.ToggleTransferManager();
        Assert.False(mediator.IsTransferManagerVisible);
        Assert.Equal(2, callbackCount);
    }

    [Fact]
    public void TestSetBarVisibleRaisesLayoutChangedOnlyOnChange()
    {
        var directoryServiceMock = new Mock<IDirectoryService>();
        var mediator = new FilesOperationsMediator(directoryServiceMock.Object);
        var callbackCount = 0;
        mediator.PanelLayoutChanged += (_, _) => callbackCount++;

        Assert.All(Enum.GetValues<ViewBar>(), bar => Assert.True(mediator.IsBarVisible(bar)));

        mediator.SetBarVisible(ViewBar.TabBar, false);
        mediator.SetBarVisible(ViewBar.TabBar, false);
        Assert.False(mediator.IsBarVisible(ViewBar.TabBar));
        Assert.True(mediator.IsBarVisible(ViewBar.ButtonBar));

        mediator.SetBarVisible(ViewBar.TabBar, true);
        Assert.True(mediator.IsBarVisible(ViewBar.TabBar));
        Assert.Equal(2, callbackCount);
    }

    [Fact]
    public void TestToggleSearchVisibility()
    {
        var searchViewModelMock = new Mock<ISearchViewModel>();
        searchViewModelMock
            .Setup(m => m.ToggleSearch())
            .Verifiable();
        var activeFilesPanelViewModelMock = new Mock<IFilesPanelViewModel>();
        activeFilesPanelViewModelMock
            .SetupGet(m => m.SearchViewModel)
            .Returns(searchViewModelMock.Object);
        var inactiveFilesPanelViewModelMock = new Mock<IFilesPanelViewModel>();
        var directoryServiceMock = new Mock<IDirectoryService>();

        var mediator = new FilesOperationsMediator(directoryServiceMock.Object);
        mediator.Register(activeFilesPanelViewModelMock.Object, inactiveFilesPanelViewModelMock.Object);

        mediator.ToggleSearchPanelVisibility();

        searchViewModelMock
            .Verify(m => m.ToggleSearch(), Times.Once);
    }

    [Fact]
    public void TestRemotePanelPlacementAndClose()
    {
        var leftPanel = new Mock<IFilesPanelViewModel>();
        var rightPanel = new Mock<IFilesPanelViewModel>();
        leftPanel.SetupGet(panel => panel.CurrentDirectory).Returns(Directory);
        rightPanel.SetupGet(panel => panel.CurrentDirectory).Returns(NewDirectory);
        var mediator = new FilesOperationsMediator(new Mock<IDirectoryService>().Object);
        mediator.Register(leftPanel.Object, rightPanel.Object);
        var remotePanel = new FtpRemotePanelViewModel(
            new Uri("ftp://example.org/"), new NetworkCredential("anonymous", "guest@example.org"),
            null, () => NewDirectory, null, null, null, leftPanel.Object.Activate, false, null, null, null);
        var callbackCount = 0;
        mediator.RemotePanelChanged += (_, _) => callbackCount++;

        mediator.ShowRemotePanel(remotePanel, leftPanel.Object);

        Assert.Same(remotePanel, mediator.RemotePanelViewModel);
        Assert.Same(leftPanel.Object, mediator.RemotePanelOwner);

        mediator.CloseRemotePanel();

        Assert.Null(mediator.RemotePanelViewModel);
        Assert.Null(mediator.RemotePanelOwner);
        Assert.Equal(2, callbackCount);
    }

    [Theory]
    [InlineData(1.1, 1.1)]
    [InlineData(0.1, FilesOperationsMediator.MinZoomLevel)]
    [InlineData(10.0, FilesOperationsMediator.MaxZoomLevel)]
    [InlineData(1.23456, 1.23)]
    public void TestSetZoomLevelClampsAndRounds(double requested, double expected)
    {
        var mediator = new FilesOperationsMediator(new Mock<IDirectoryService>().Object);
        var layoutChanges = 0;
        mediator.PanelLayoutChanged += (_, _) => layoutChanges++;

        mediator.SetZoomLevel(requested);

        Assert.Equal(expected, mediator.ZoomLevel);
        Assert.Equal(1, layoutChanges);
    }

    [Fact]
    public void TestSetZoomLevelIgnoresInvalidAndUnchangedValues()
    {
        var mediator = new FilesOperationsMediator(new Mock<IDirectoryService>().Object);
        var layoutChanges = 0;
        mediator.PanelLayoutChanged += (_, _) => layoutChanges++;

        mediator.SetZoomLevel(double.NaN);
        mediator.SetZoomLevel(double.PositiveInfinity);
        mediator.SetZoomLevel(1.0);

        Assert.Equal(1.0, mediator.ZoomLevel);
        Assert.Equal(0, layoutChanges);
    }
}