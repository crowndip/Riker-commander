using System.Threading;
using System.Threading.Tasks;
using System.Reactive;
using System.Reactive.Threading.Tasks;
using Moq;
using ReactiveUI.Reactive;
using RikerCommander.Services.Abstractions;
using RikerCommander.Services.Abstractions.Models.Viewer;
using RikerCommander.ViewModels.Implementations.Dialogs;
using RikerCommander.ViewModels.Implementations.Dialogs.NavigationParameters;
using Xunit;

namespace RikerCommander.ViewModels.Tests.Dialogs;

public sealed class FileViewerDialogViewModelTests
{
    [Fact]
    public async Task NavigatesBetweenProvidedFilesWhileKeepingInitialSelection()
    {
        var paths = new[] {"first.txt", "focused.txt", "last.txt"};
        var viewer = new Mock<IFileViewerService>();
        viewer.Setup(service => service.ReadPageAsync(
                It.IsAny<string>(), 0, It.IsAny<int>(), It.IsAny<FileViewerMode>(),
                It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((string path, long offset, int pageSize, FileViewerMode mode, string encoding,
                CancellationToken token) => new FileViewerPage
            {
                FilePath = path,
                Offset = offset,
                BytesRead = 0,
                FileLength = 0,
                Content = path,
                EncodingName = "utf-8"
            });
        var viewModel = new FileViewerDialogViewModel(viewer.Object);

        await viewModel.ActivateAsync(new FileViewerNavigationParameter(paths[1], paths, 1));
        Assert.Equal(paths[1], viewModel.FilePath);
        Assert.True(viewModel.CanNavigatePreviousFile);
        Assert.True(viewModel.CanNavigateNextFile);

        await ((ReactiveCommand<Unit, Unit>)viewModel.NextFileCommand).Execute().ToTask();
        Assert.Equal(paths[2], viewModel.FilePath);
        Assert.False(viewModel.CanNavigateNextFile);

        await ((ReactiveCommand<Unit, Unit>)viewModel.PreviousFileCommand).Execute().ToTask();
        Assert.Equal(paths[1], viewModel.FilePath);
        await ((ReactiveCommand<Unit, Unit>)viewModel.PreviousFileCommand).Execute().ToTask();
        Assert.Equal(paths[0], viewModel.FilePath);
        Assert.False(viewModel.CanNavigatePreviousFile);

        viewer.Verify(service => service.ReadPageAsync(
            It.IsAny<string>(), 0, It.IsAny<int>(), It.IsAny<FileViewerMode>(),
            It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Exactly(4));
    }

    [Fact]
    public void NavigationParameterRequiresInitialPathToMatchItsIndex()
    {
        Assert.Throws<System.ArgumentException>(() =>
            new FileViewerNavigationParameter("first.txt", new[] {"first.txt", "second.txt"}, 1));
    }
}
