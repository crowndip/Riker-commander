using System.Threading.Tasks;
using RikerCommander.ViewModels.Implementations.Behaviors;
using RikerCommander.ViewModels.Implementations.Dialogs.NavigationParameters;
using RikerCommander.ViewModels.Implementations.Dialogs.Properties;
using RikerCommander.ViewModels.Services.Interfaces;
using Moq;
using Xunit;

namespace RikerCommander.ViewModels.Tests;

public class PropertiesBehaviorTests
{
    private const string Path = "path";

    [Fact]
    public async Task TestDirectoryPropertiesBehavior()
    {
        FileSystemNodeNavigationParameter parameter = null;
        var dialogServiceMock = new Mock<IDialogService>();
        dialogServiceMock
            .Setup(m => m.ShowDialogAsync(
                nameof(DirectoryInformationDialogViewModel), It.IsAny<FileSystemNodeNavigationParameter>()))
            .Callback<string, FileSystemNodeNavigationParameter>((_, p) => parameter = p)
            .Returns(Task.CompletedTask);
        var shellPropertiesServiceMock = new Mock<IShellPropertiesService>();
        shellPropertiesServiceMock.Setup(m => m.TryShowProperties(Path)).Returns(false);

        var behavior = new DirectoryPropertiesBehavior(dialogServiceMock.Object, shellPropertiesServiceMock.Object);
        await behavior.ShowPropertiesAsync(Path);

        Assert.NotNull(parameter);
        Assert.Equal(Path, parameter.NodePath);
        shellPropertiesServiceMock.Verify(m => m.TryShowProperties(Path), Times.Once);
    }

    [Fact]
    public async Task FilePropertiesUsesSystemSheetWhenAvailable()
    {
        var dialogServiceMock = new Mock<IDialogService>();
        var shellPropertiesServiceMock = new Mock<IShellPropertiesService>();
        shellPropertiesServiceMock.Setup(m => m.TryShowProperties(Path)).Returns(true);
        var behavior = new FilePropertiesBehavior(dialogServiceMock.Object, shellPropertiesServiceMock.Object);

        await behavior.ShowPropertiesAsync(Path);

        shellPropertiesServiceMock.Verify(m => m.TryShowProperties(Path), Times.Once);
        dialogServiceMock.Verify(m => m.ShowDialogAsync(
            It.IsAny<string>(), It.IsAny<FileSystemNodeNavigationParameter>()), Times.Never);
    }

    [Fact]
    public async Task TestFilePropertiesBehavior()
    {
        FileSystemNodeNavigationParameter parameter = null;
        var dialogServiceMock = new Mock<IDialogService>();
        dialogServiceMock
            .Setup(m => m.ShowDialogAsync(
                nameof(FileInformationDialogViewModel), It.IsAny<FileSystemNodeNavigationParameter>()))
            .Callback<string, FileSystemNodeNavigationParameter>((_, p) => parameter = p)
            .Returns(Task.CompletedTask);
        var shellPropertiesServiceMock = new Mock<IShellPropertiesService>();
        shellPropertiesServiceMock.Setup(m => m.TryShowProperties(Path)).Returns(false);

        var behavior = new FilePropertiesBehavior(dialogServiceMock.Object, shellPropertiesServiceMock.Object);
        await behavior.ShowPropertiesAsync(Path);

        Assert.NotNull(parameter);
        Assert.Equal(Path, parameter.NodePath);
        shellPropertiesServiceMock.Verify(m => m.TryShowProperties(Path), Times.Once);
    }
}
