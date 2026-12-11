using RikerCommander.ViewModels.Implementations.MainWindow.FilePanels.Nodes;
using RikerCommander.ViewModels.Interfaces.MainWindow.FilePanels;
using RikerCommander.ViewModels.Interfaces.MainWindow.FilePanels.Tabs;
using RikerCommander.ViewModels.Services.Interfaces;
using RikerCommander.Services.Abstractions;
using Moq;
using Moq.AutoMock;
using Xunit;

namespace RikerCommander.ViewModels.Tests.FilePanels;

public class DirectoryViewModelTests
{
    private const string FullPath = "/home/rikercommander";

    private readonly AutoMocker _autoMocker;

    public DirectoryViewModelTests()
    {
        _autoMocker = new AutoMocker();
        _autoMocker.Use(true);
    }

    [Fact]
    public void TestOpenInNewTabCommand()
    {
        var tabListMock = new Mock<ITabsListViewModel>();
        tabListMock
            .Setup(m => m.CreateNewTab(FullPath))
            .Verifiable();
        var filesPanelMock = new Mock<IFilesPanelViewModel>();
        filesPanelMock
            .SetupGet(m => m.TabsListViewModel)
            .Returns(tabListMock.Object);
        _autoMocker
            .Setup<IFilesOperationsMediator, IFilesPanelViewModel>(m => m.ActiveFilesPanelViewModel)
            .Returns(filesPanelMock.Object);

        var viewModel = _autoMocker.CreateInstance<DirectoryViewModel>();
        viewModel.FullPath = FullPath;

        Assert.True(viewModel.OpenInNewTabCommand.CanExecute(null));
        viewModel.OpenInNewTabCommand.Execute(null);

        tabListMock
            .Verify(m => m.CreateNewTab(FullPath), Times.Once);
    }

    [Fact]
    public void TestOpenInNewTabOnOppositePanelCommand()
    {
        var tabListMock = new Mock<ITabsListViewModel>();
        tabListMock
            .Setup(m => m.CreateNewTab(FullPath))
            .Verifiable();
        var filesPanelMock = new Mock<IFilesPanelViewModel>();
        filesPanelMock
            .SetupGet(m => m.TabsListViewModel)
            .Returns(tabListMock.Object);
        _autoMocker
            .Setup<IFilesOperationsMediator, IFilesPanelViewModel>(m => m.InactiveFilesPanelViewModel)
            .Returns(filesPanelMock.Object);

        var viewModel = _autoMocker.CreateInstance<DirectoryViewModel>();
        viewModel.FullPath = FullPath;

        Assert.True(viewModel.OpenInNewTabOnOppositePanelCommand.CanExecute(null));
        viewModel.OpenInNewTabOnOppositePanelCommand.Execute(null);

        tabListMock
            .Verify(m => m.CreateNewTab(FullPath), Times.Once);
    }

    [Fact]
    public void TestCalculatedDirectorySize()
    {
        const long size = 4096;
        const string formattedSize = "4 KiB";
        _autoMocker
            .Setup<IFileSizeFormatter, string>(formatter => formatter.GetFormattedSize(size))
            .Returns(formattedSize);
        var viewModel = _autoMocker.CreateInstance<DirectoryViewModel>();

        viewModel.SetCalculatedSize(size);

        Assert.Equal(size, viewModel.CalculatedSize);
        Assert.Equal(formattedSize, viewModel.FormattedSize);
    }
}