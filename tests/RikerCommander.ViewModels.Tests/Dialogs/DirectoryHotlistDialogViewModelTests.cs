using System.IO;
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

        Assert.Equal(favorites, viewModel.Directories);
        Assert.Equal("C:\\Work", viewModel.SelectedDirectory);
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
        Assert.Contains(currentDirectory, viewModel.Directories);

        viewModel.SelectedDirectory = "C:\\Work";
        viewModel.RemoveSelectedCommand.Execute(null);

        service.Verify(value => value.RemoveDirectory("C:\\Work"), Times.Once);
        Assert.DoesNotContain("C:\\Work", viewModel.Directories);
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
