using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using RikerCommander.Services.Abstractions;
using RikerCommander.ViewModels.Implementations;
using RikerCommander.ViewModels.Interfaces.MainWindow.Directories;
using RikerCommander.ViewModels.Interfaces.MainWindow.Drives;
using RikerCommander.ViewModels.Interfaces.MainWindow.FilePanels;
using RikerCommander.ViewModels.Interfaces.MainWindow.FilePanels.Nodes;
using RikerCommander.ViewModels.Interfaces.MainWindow.FilePanels.Tabs;
using RikerCommander.ViewModels.Interfaces.MainWindow.Operations;
using RikerCommander.ViewModels.Interfaces.MainWindow.OperationsStates;
using RikerCommander.ViewModels.Interfaces.Menu;
using RikerCommander.ViewModels.Services.Implementations;
using RikerCommander.ViewModels.Services.Interfaces;
using Moq;
using Moq.AutoMock;
using Xunit;

namespace RikerCommander.ViewModels.Tests;

public class MainWindowViewModelTests
{
    private readonly AutoMocker _autoMocker;

    public MainWindowViewModelTests()
    {
        _autoMocker = new AutoMocker();
    }

    [Fact]
    public void TestFilePanelsRegistrations()
    {
        var leftFilePanelViewModelMock = new Mock<IFilesPanelViewModel>();
        var tabsListViewModelMock = new Mock<ITabsListViewModel>();
        leftFilePanelViewModelMock
            .Setup(m => m.TabsListViewModel)
            .Returns(tabsListViewModelMock.Object);
        var rightFilePanelViewModelMock = new Mock<IFilesPanelViewModel>();
        var operationsViewModelMock = new Mock<IOperationsViewModel>();
        var menuViewModelMock = new Mock<IMenuViewModel>();
        var operationsStateViewModelMock = new Mock<IOperationsStateViewModel>();
        var topOperationsViewModelMock = new Mock<ITopOperationsViewModel>();
        var drivesListViewModelMock = new Mock<IDrivesListViewModel>();
        var fileOperationsMediatorMock = new Mock<IFilesOperationsMediator>();
        fileOperationsMediatorMock
            .Setup(m => m.Register(It.IsAny<IFilesPanelViewModel>(), It.IsAny<IFilesPanelViewModel>()))
            .Verifiable();
        fileOperationsMediatorMock
            .Setup(m => m.ActiveFilesPanelViewModel)
            .Returns(leftFilePanelViewModelMock.Object);
        var favouriteDirectoriesListViewModelMock = new Mock<IFavouriteDirectoriesListViewModel>();
        var fileViewerServiceMock = new Mock<IFileViewerService>();

        var mainWindowViewModel = new MainWindowViewModel(
            fileOperationsMediatorMock.Object,
            operationsViewModelMock.Object,
            leftFilePanelViewModelMock.Object,
            rightFilePanelViewModelMock.Object,
            menuViewModelMock.Object,
            operationsStateViewModelMock.Object,
            topOperationsViewModelMock.Object,
            drivesListViewModelMock.Object,
            favouriteDirectoriesListViewModelMock.Object,
            fileViewerServiceMock.Object);

        Assert.Equal(tabsListViewModelMock.Object, mainWindowViewModel.ActiveTabsListViewModel);
        Assert.Equal(leftFilePanelViewModelMock.Object, mainWindowViewModel.LeftFilesPanelViewModel);
        Assert.Equal(rightFilePanelViewModelMock.Object, mainWindowViewModel.RightFilesPanelViewModel);
        Assert.Equal(menuViewModelMock.Object, mainWindowViewModel.MenuViewModel);
        Assert.Equal(operationsViewModelMock.Object, mainWindowViewModel.OperationsViewModel);
        Assert.Equal(operationsStateViewModelMock.Object, mainWindowViewModel.OperationsStateViewModel);
        Assert.Equal(topOperationsViewModelMock.Object, mainWindowViewModel.TopOperationsViewModel);
        Assert.Equal(drivesListViewModelMock.Object, mainWindowViewModel.DrivesListViewModel);
        Assert.Equal(favouriteDirectoriesListViewModelMock.Object,
            mainWindowViewModel.FavouriteDirectoriesListViewModel);

        fileOperationsMediatorMock
            .Verify(m => m.Register(It.IsAny<IFilesPanelViewModel>(), It.IsAny<IFilesPanelViewModel>()),
                Times.Once);
    }

    [Fact]
    public async System.Threading.Tasks.Task TestCommandLineRunsTrimmedTextAndClearsIt()
    {
        var panelMock = new Mock<IFilesPanelViewModel>();
        panelMock.SetupGet(panel => panel.CurrentDirectory).Returns("C:\\work");
        panelMock.SetupGet(panel => panel.SelectedFileSystemNodes).Returns(new List<IFileSystemNodeViewModel>());
        var otherPanelMock = new Mock<IFilesPanelViewModel>();
        otherPanelMock.SetupGet(panel => panel.SelectedFileSystemNodes).Returns(new List<IFileSystemNodeViewModel>());
        var menuMock = new Mock<IMenuViewModel>();
        var mediator = new FilesOperationsMediator(Mock.Of<IDirectoryService>());
        var viewModel = new MainWindowViewModel(
            mediator,
            Mock.Of<IOperationsViewModel>(),
            panelMock.Object,
            otherPanelMock.Object,
            menuMock.Object,
            Mock.Of<IOperationsStateViewModel>(),
            Mock.Of<ITopOperationsViewModel>(),
            Mock.Of<IDrivesListViewModel>(),
            Mock.Of<IFavouriteDirectoriesListViewModel>(),
            Mock.Of<IFileViewerService>());

        Assert.Equal("C:\\work>", viewModel.CommandLinePrompt);
        Assert.True(viewModel.IsCommandLineVisible);

        viewModel.RunCommandLineCommand.Execute(null);
        menuMock.Verify(menu => menu.RunCommandLineAsync(It.IsAny<string>()), Times.Never);

        viewModel.CommandLineText = "  dir /b  ";
        viewModel.RunCommandLineCommand.Execute(null);
        await System.Threading.Tasks.Task.Delay(200);

        menuMock.Verify(menu => menu.RunCommandLineAsync("dir /b"), Times.Once);
        Assert.Equal(string.Empty, viewModel.CommandLineText);

        mediator.SetBarVisible(ViewBar.CommandLine, false);
        Assert.False(viewModel.IsCommandLineVisible);
    }

    [Fact]
    public void TestQuickViewUsesInactivePanelAndFollowsPanelActivation()
    {
        var leftFilePanelViewModelMock = new Mock<IFilesPanelViewModel>();
        leftFilePanelViewModelMock.SetupGet(panel => panel.CurrentDirectory).Returns("left");
        leftFilePanelViewModelMock.SetupGet(panel => panel.SelectedFileSystemNodes)
            .Returns(new List<IFileSystemNodeViewModel>());
        var rightFilePanelViewModelMock = new Mock<IFilesPanelViewModel>();
        rightFilePanelViewModelMock.SetupGet(panel => panel.CurrentDirectory).Returns("right");
        rightFilePanelViewModelMock.SetupGet(panel => panel.SelectedFileSystemNodes)
            .Returns(new List<IFileSystemNodeViewModel>());
        var directoryServiceMock = new Mock<RikerCommander.Services.Abstractions.IDirectoryService>();
        var mediator = new FilesOperationsMediator(directoryServiceMock.Object);

        var mainWindowViewModel = new MainWindowViewModel(
            mediator,
            Mock.Of<IOperationsViewModel>(),
            leftFilePanelViewModelMock.Object,
            rightFilePanelViewModelMock.Object,
            Mock.Of<IMenuViewModel>(),
            Mock.Of<IOperationsStateViewModel>(),
            Mock.Of<ITopOperationsViewModel>(),
            Mock.Of<IDrivesListViewModel>(),
            Mock.Of<IFavouriteDirectoriesListViewModel>(),
            Mock.Of<IFileViewerService>());

        mediator.ToggleQuickView();

        Assert.True(mainWindowViewModel.ShowRightQuickView);
        Assert.False(mainWindowViewModel.ShowRightFilesPanel);
        Assert.False(mainWindowViewModel.ShowLeftQuickView);

        rightFilePanelViewModelMock.Raise(panel => panel.Activated += null, EventArgs.Empty);

        Assert.True(mainWindowViewModel.ShowLeftQuickView);
        Assert.False(mainWindowViewModel.ShowLeftFilesPanel);
        Assert.False(mainWindowViewModel.ShowRightQuickView);
    }

    [Fact]
    public void TestSizeTreeReplacesInactivePanelAndClosesQuickView()
    {
        // No current directory, so opening the size tree does not start scanning a real drive.
        var leftFilePanelViewModelMock = new Mock<IFilesPanelViewModel>();
        leftFilePanelViewModelMock.SetupGet(panel => panel.SelectedFileSystemNodes)
            .Returns(new List<IFileSystemNodeViewModel>());
        var rightFilePanelViewModelMock = new Mock<IFilesPanelViewModel>();
        rightFilePanelViewModelMock.SetupGet(panel => panel.SelectedFileSystemNodes)
            .Returns(new List<IFileSystemNodeViewModel>());
        var mediator = new FilesOperationsMediator(new Mock<RikerCommander.Services.Abstractions.IDirectoryService>().Object);

        var mainWindowViewModel = new MainWindowViewModel(
            mediator,
            Mock.Of<IOperationsViewModel>(),
            leftFilePanelViewModelMock.Object,
            rightFilePanelViewModelMock.Object,
            Mock.Of<IMenuViewModel>(),
            Mock.Of<IOperationsStateViewModel>(),
            Mock.Of<ITopOperationsViewModel>(),
            Mock.Of<IDrivesListViewModel>(),
            Mock.Of<IFavouriteDirectoriesListViewModel>(),
            Mock.Of<IFileViewerService>());

        mediator.ToggleQuickView();
        mediator.ToggleSizeTree();

        Assert.True(mainWindowViewModel.SizeTreeViewModel.IsVisible);
        Assert.True(mainWindowViewModel.ShowRightSizeTree);
        Assert.False(mainWindowViewModel.ShowRightQuickView);
        Assert.False(mainWindowViewModel.ShowRightFilesPanel);
        Assert.True(mainWindowViewModel.ShowLeftFilesPanel);

        rightFilePanelViewModelMock.Raise(panel => panel.Activated += null, EventArgs.Empty);

        Assert.True(mainWindowViewModel.ShowLeftSizeTree);
        Assert.False(mainWindowViewModel.ShowLeftFilesPanel);
        Assert.True(mainWindowViewModel.ShowRightFilesPanel);

        mainWindowViewModel.SizeTreeViewModel.CloseCommand.Execute(null);

        Assert.False(mediator.IsSizeTreeEnabled);
        Assert.True(mainWindowViewModel.ShowLeftFilesPanel);
        Assert.True(mainWindowViewModel.ShowRightFilesPanel);
    }

    [Fact]
    public void TestSearchCommand()
    {
        _autoMocker
            .Setup<IFilesOperationsMediator>(m => m.ToggleSearchPanelVisibility())
            .Verifiable();

        var mainWindowViewModel = _autoMocker.CreateInstance<MainWindowViewModel>();

        Assert.True(mainWindowViewModel.SearchCommand.CanExecute(null));
        mainWindowViewModel.SearchCommand.Execute(null);

        _autoMocker
            .Verify<IFilesOperationsMediator>(m => m.ToggleSearchPanelVisibility(), Times.Once);
    }

    [Fact]
    public void TestSwitchPanelCommand()
    {
        var filePanelViewModelMock = new Mock<IFilesPanelViewModel>();
        _autoMocker
            .Setup<IFilesOperationsMediator, IFilesPanelViewModel>(m => m.InactiveFilesPanelViewModel)
            .Returns(filePanelViewModelMock.Object);

        var mainWindowViewModel = _autoMocker.CreateInstance<MainWindowViewModel>();

        Assert.True(mainWindowViewModel.SwitchPanelCommand.CanExecute(null));
        mainWindowViewModel.SwitchPanelCommand.Execute(null);

        filePanelViewModelMock.Verify(m => m.Activate(), Times.Once);
    }

    [Fact]
    public void TestFocusDirectorySelectorCommand()
    {
        var directorySelectorMock = new Mock<IDirectorySelectorViewModel>();
        var filePanelViewModelMock = new Mock<IFilesPanelViewModel>();
        filePanelViewModelMock
            .Setup(m => m.DirectorySelectorViewModel)
            .Returns(directorySelectorMock.Object);
        _autoMocker
            .Setup<IFilesOperationsMediator, IFilesPanelViewModel>(m => m.ActiveFilesPanelViewModel)
            .Returns(filePanelViewModelMock.Object);

        var mainWindowViewModel = _autoMocker.CreateInstance<MainWindowViewModel>();

        Assert.True(mainWindowViewModel.FocusDirectorySelectorCommand.CanExecute(null));
        mainWindowViewModel.FocusDirectorySelectorCommand.Execute(null);

        directorySelectorMock.Verify(m => m.Activate(), Times.Once);
    }

    [Fact]
    public void TestActivePanelChanged()
    {
        var activeDirectorySelectorMock = new Mock<IDirectorySelectorViewModel>();
        var activeTabListViewModelMock = new Mock<ITabsListViewModel>();
        var activeFilePanelViewModelMock = new Mock<IFilesPanelViewModel>();
        activeFilePanelViewModelMock
            .Setup(m => m.DirectorySelectorViewModel)
            .Returns(activeDirectorySelectorMock.Object);
        activeFilePanelViewModelMock
            .Setup(m => m.TabsListViewModel)
            .Returns(activeTabListViewModelMock.Object);
        _autoMocker
            .Setup<IFilesOperationsMediator, IFilesPanelViewModel>(m => m.ActiveFilesPanelViewModel)
            .Returns(activeFilePanelViewModelMock.Object);
        var inactiveDirectorySelectorMock = new Mock<IDirectorySelectorViewModel>();
        var inactiveTabListViewModelMock = new Mock<ITabsListViewModel>();
        var inactiveFilePanelViewModelMock = new Mock<IFilesPanelViewModel>();
        inactiveFilePanelViewModelMock
            .Setup(m => m.DirectorySelectorViewModel)
            .Returns(inactiveDirectorySelectorMock.Object);
        inactiveFilePanelViewModelMock
            .Setup(m => m.TabsListViewModel)
            .Returns(inactiveTabListViewModelMock.Object);
        _autoMocker
            .Setup<IFilesOperationsMediator, IFilesPanelViewModel>(m => m.InactiveFilesPanelViewModel)
            .Returns(activeFilePanelViewModelMock.Object);

        var mainWindowViewModel = _autoMocker.CreateInstance<MainWindowViewModel>();

        Assert.Equal(activeDirectorySelectorMock.Object, mainWindowViewModel.ActiveDirectorySelectorViewModel);
        Assert.Equal(activeTabListViewModelMock.Object, mainWindowViewModel.ActiveTabsListViewModel);

        _autoMocker
            .Setup<IFilesOperationsMediator, IFilesPanelViewModel>(m => m.ActiveFilesPanelViewModel)
            .Returns(inactiveFilePanelViewModelMock.Object);
        _autoMocker
            .Setup<IFilesOperationsMediator, IFilesPanelViewModel>(m => m.InactiveFilesPanelViewModel)
            .Returns(activeFilePanelViewModelMock.Object);
        var notifyPropertyChanged = (INotifyPropertyChanged) mainWindowViewModel;
        var properties = new List<string>();
        notifyPropertyChanged.PropertyChanged += (sender, args) => properties.Add(args.PropertyName);

        _autoMocker
            .GetMock<IFilesOperationsMediator>()
            .Raise(m => m.ActiveFilesPanelChanged += null, EventArgs.Empty);

        Assert.Equal(inactiveDirectorySelectorMock.Object, mainWindowViewModel.ActiveDirectorySelectorViewModel);
        Assert.Equal(inactiveTabListViewModelMock.Object, mainWindowViewModel.ActiveTabsListViewModel);

        var expectedProperties = new[]
        {
            nameof(mainWindowViewModel.ActiveDirectorySelectorViewModel),
            nameof(mainWindowViewModel.ActiveTabsListViewModel)
        };
        Assert.True(expectedProperties.All(p => properties.Contains(p)));
    }
}