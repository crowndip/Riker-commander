using System.IO;
using System.Linq;
using RikerCommander.Services.Abstractions;
using RikerCommander.ViewModels.Implementations.Dialogs;
using RikerCommander.ViewModels.Implementations.Dialogs.NavigationParameters;
using RikerCommander.ViewModels.Interfaces.MainWindow.FilePanels;
using RikerCommander.ViewModels.Services.Interfaces;
using Moq;
using Xunit;

namespace RikerCommander.ViewModels.Tests.Dialogs;

public class DirectoryHotlistDialogViewModelTests
{
    [Fact]
    public void ActivateLoadsFavoritesAndSelectsFirstEntry()
    {
        var favorites = new[] { "C:\\Work", "D:\\Archive" };
        var service = new Mock<IFavouriteDirectoriesService>();
        service.SetupGet(value => value.FavouriteDirectories).Returns(favorites);

        var viewModel = new DirectoryHotlistDialogViewModel(service.Object, Mock.Of<IFilesOperationsMediator>());
        viewModel.Activate(new DirectoryHotlistNavigationParameter("C:\\Work"));

        Assert.Equal(favorites, viewModel.Directories.Select(entry => entry.FullPath));
        Assert.Equal("C:\\Work", viewModel.SelectedDirectory);
        Assert.Equal("Work", viewModel.SelectedEntry.DisplayName);
        Assert.Equal(string.Empty, viewModel.StatusMessage);
    }

    [Fact]
    public void AddAndRemoveCommandsUseCapturedCurrentDirectoryAndSelection()
    {
        var currentDirectory = Path.GetTempPath();
        var favorites = new System.Collections.Generic.List<string> { "C:\\Work" };
        var service = new Mock<IFavouriteDirectoriesService>();
        service.SetupGet(value => value.FavouriteDirectories).Returns(() => favorites);
        service.Setup(value => value.AddDirectory(currentDirectory)).Callback(() => favorites.Add(currentDirectory));
        service.Setup(value => value.RemoveDirectory("C:\\Work")).Callback(() => favorites.Remove("C:\\Work"));

        var viewModel = new DirectoryHotlistDialogViewModel(service.Object, Mock.Of<IFilesOperationsMediator>());
        viewModel.Activate(new DirectoryHotlistNavigationParameter(currentDirectory));
        viewModel.AddCurrentDirectoryCommand.Execute(null);

        service.Verify(value => value.AddDirectory(currentDirectory), Times.Once);
        Assert.Contains(viewModel.Directories, entry => entry.FullPath == currentDirectory);

        viewModel.SelectedEntry = viewModel.Directories.First(entry => entry.FullPath == "C:\\Work");
        viewModel.RemoveSelectedCommand.Execute(null);

        service.Verify(value => value.RemoveDirectory("C:\\Work"), Times.Once);
        Assert.DoesNotContain(viewModel.Directories, entry => entry.FullPath == "C:\\Work");
    }

    [Fact]
    public void SaveDisplayNameChangesAliasWithoutChangingDirectoryPath()
    {
        var path = Path.GetTempPath();
        var name = "Before";
        var service = new Mock<IFavouriteDirectoriesService>();
        service.SetupGet(value => value.FavouriteDirectories).Returns(() => new[] { path });
        service.Setup(value => value.GetDirectoryName(path)).Returns(() => name);
        service.Setup(value => value.SetDirectoryName(path, "Projects"))
            .Callback(() => name = "Projects");
        var viewModel = new DirectoryHotlistDialogViewModel(service.Object, Mock.Of<IFilesOperationsMediator>());
        viewModel.Activate(new DirectoryHotlistNavigationParameter(path));
        viewModel.DisplayName = "Projects";

        viewModel.SaveDisplayNameCommand.Execute(null);

        service.Verify(value => value.SetDirectoryName(path, "Projects"), Times.Once);
        Assert.Equal(path, viewModel.SelectedDirectory);
        Assert.Equal("Projects", viewModel.SelectedEntry.DisplayName);
    }

    [Fact]
    public void MoveCommandsPersistOrderAndKeepTheSelectedEntry()
    {
        var paths = new System.Collections.Generic.List<string> { "C:\\Work", "D:\\Archive", "E:\\Notes" };
        var service = new Mock<IFavouriteDirectoriesService>();
        service.SetupGet(value => value.FavouriteDirectories).Returns(() => paths);
        service.Setup(value => value.MoveDirectory(It.IsAny<int>(), It.IsAny<int>()))
            .Callback<int, int>((from, to) =>
            {
                var path = paths[from];
                paths.RemoveAt(from);
                paths.Insert(to, path);
            });
        var viewModel = new DirectoryHotlistDialogViewModel(service.Object, Mock.Of<IFilesOperationsMediator>());
        viewModel.Activate(new DirectoryHotlistNavigationParameter(paths[0]));
        viewModel.SelectedEntry = viewModel.Directories[1];

        viewModel.MoveSelectedUpCommand.Execute(null);

        service.Verify(value => value.MoveDirectory(1, 0), Times.Once);
        Assert.Equal(new[] { "D:\\Archive", "C:\\Work", "E:\\Notes" },
            viewModel.Directories.Select(entry => entry.FullPath));
        Assert.Equal("D:\\Archive", viewModel.SelectedDirectory);
    }

    [Fact]
    public void MoveToTopAndBottomPersistTheSelectedDirectoryPosition()
    {
        var paths = new System.Collections.Generic.List<string> { "C:\\Work", "D:\\Archive", "E:\\Notes" };
        var service = new Mock<IFavouriteDirectoriesService>();
        service.SetupGet(value => value.FavouriteDirectories).Returns(() => paths);
        service.Setup(value => value.MoveDirectory(It.IsAny<int>(), It.IsAny<int>()))
            .Callback<int, int>((from, to) =>
            {
                var path = paths[from];
                paths.RemoveAt(from);
                paths.Insert(to, path);
            });
        var viewModel = new DirectoryHotlistDialogViewModel(service.Object, Mock.Of<IFilesOperationsMediator>());
        viewModel.Activate(new DirectoryHotlistNavigationParameter(paths[0]));
        viewModel.SelectedEntry = viewModel.Directories[1];

        viewModel.MoveSelectedToBottomCommand.Execute(null);
        viewModel.MoveSelectedToTopCommand.Execute(null);

        service.Verify(value => value.MoveDirectory(1, 2), Times.Once);
        service.Verify(value => value.MoveDirectory(2, 0), Times.Once);
        Assert.Equal("D:\\Archive", viewModel.SelectedDirectory);
        Assert.Equal(new[] { "D:\\Archive", "C:\\Work", "E:\\Notes" },
            viewModel.Directories.Select(entry => entry.FullPath));
    }

    [Fact]
    public void MovingFirstToTopAndLastToBottomDoesNotPersistAChange()
    {
        var paths = new[] { "C:\\Work", "D:\\Archive" };
        var service = new Mock<IFavouriteDirectoriesService>();
        service.SetupGet(value => value.FavouriteDirectories).Returns(paths);
        var viewModel = new DirectoryHotlistDialogViewModel(service.Object, Mock.Of<IFilesOperationsMediator>());
        viewModel.Activate(new DirectoryHotlistNavigationParameter(paths[0]));
        viewModel.SelectedEntry = viewModel.Directories[0];

        viewModel.MoveSelectedToTopCommand.Execute(null);
        viewModel.SelectedEntry = viewModel.Directories[1];
        viewModel.MoveSelectedToBottomCommand.Execute(null);

        service.Verify(value => value.MoveDirectory(It.IsAny<int>(), It.IsAny<int>()), Times.Never);
        Assert.Equal("The selected directory is already at the list boundary.", viewModel.StatusMessage);
    }

    [Fact]
    public void MovingSelectedEntryPastBoundaryDoesNotChangeStoredOrder()
    {
        var paths = new[] { "C:\\Work", "D:\\Archive" };
        var service = new Mock<IFavouriteDirectoriesService>();
        service.SetupGet(value => value.FavouriteDirectories).Returns(paths);
        var viewModel = new DirectoryHotlistDialogViewModel(service.Object, Mock.Of<IFilesOperationsMediator>());
        viewModel.Activate(new DirectoryHotlistNavigationParameter(paths[0]));
        viewModel.SelectedEntry = viewModel.Directories[0];

        viewModel.MoveSelectedUpCommand.Execute(null);

        service.Verify(value => value.MoveDirectory(It.IsAny<int>(), It.IsAny<int>()), Times.Never);
        Assert.Equal("The selected directory is already at the list boundary.", viewModel.StatusMessage);
    }

    [Fact]
    public void OpenCommandNavigatesActivePanelAndClosesDialog()
    {
        var path = Path.GetTempPath();
        var panel = new Mock<IFilesPanelViewModel>();
        var mediator = new Mock<IFilesOperationsMediator>();
        mediator.SetupGet(value => value.ActiveFilesPanelViewModel).Returns(panel.Object);
        var service = new Mock<IFavouriteDirectoriesService>();
        service.SetupGet(value => value.FavouriteDirectories).Returns(new[] { path });
        var viewModel = new DirectoryHotlistDialogViewModel(service.Object, mediator.Object);
        var closeRequested = false;
        viewModel.CloseRequested += (_, _) => closeRequested = true;
        viewModel.Activate(new DirectoryHotlistNavigationParameter(path));

        viewModel.OpenSelectedCommand.Execute(null);

        panel.VerifySet(value => value.CurrentDirectory = path, Times.Once);
        Assert.True(closeRequested);
    }
}
