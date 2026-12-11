using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Runtime.CompilerServices;
using RikerCommander.Services.Abstractions;
using RikerCommander.ViewModels.Implementations.MainWindow;
using RikerCommander.ViewModels.Interfaces.MainWindow.FilePanels;
using RikerCommander.ViewModels.Implementations.MainWindow.FilePanels;
using RikerCommander.ViewModels.Services.Interfaces;
using Moq;
using Moq.AutoMock;
using Xunit;

namespace RikerCommander.ViewModels.Tests.Services;

public class ClipboardOperationsViewModelTests
{
    private const string Directory = "Dir";
    private const string File = "File";

    private readonly AutoMocker _autoMocker;

    public ClipboardOperationsViewModelTests()
    {
        _autoMocker = new AutoMocker();
    }

    [Fact]
    public void TestCopyToClipboardCommand()
    {
        _autoMocker
            .Setup<INodesSelectionService, IReadOnlyList<string>>(m => m.SelectedNodes)
            .Returns(new[] {File});
        _autoMocker
            .Setup<IClipboardOperationsService>(m => m.CopyFilesAsync(
                It.Is<IReadOnlyList<string>>(l => l.Single() == File)))
            .Verifiable();

        var viewModel = _autoMocker.CreateInstance<ClipboardOperationsViewModel>();

        Assert.True(viewModel.CopyToClipboardCommand.CanExecute(null));

        viewModel.CopyToClipboardCommand.Execute(null);

        _autoMocker
            .Verify<IClipboardOperationsService>(m => m.CopyFilesAsync(
                    It.Is<IReadOnlyList<string>>(l => l.Single() == File)),
                Times.Once);
    }

    [Fact]
    public void TestPasteFromClipboardCommand()
    {
        _autoMocker
            .Setup<IDirectoryService, string>(m => m.SelectedDirectory)
            .Returns(Directory);

        var viewModel = _autoMocker.CreateInstance<ClipboardOperationsViewModel>();

        Assert.True(viewModel.CopyToClipboardCommand.CanExecute(null));

        _autoMocker
            .GetMock<IFilePanelDirectoryObserver>()
            .Raise(m => m.CurrentDirectoryChanged += null, EventArgs.Empty);

        Assert.True(viewModel.PasteFromClipboardCommand.CanExecute(null));

        viewModel.PasteFromClipboardCommand.Execute(null);

        _autoMocker
            .Verify<IClipboardOperationsService>(m => m.PasteFilesAsync(Directory),
                Times.Once);
    }

    [Fact]
    public void TestCutToClipboardCommandDelegatesToService()
    {
        _autoMocker
            .Setup<INodesSelectionService, IReadOnlyList<string>>(m => m.SelectedNodes)
            .Returns(new[] {File});

        var viewModel = _autoMocker.CreateInstance<ClipboardOperationsViewModel>();

        viewModel.CutToClipboardCommand.Execute(null);

        _autoMocker
            .Verify<IClipboardOperationsService>(m => m.CutFilesAsync(
                    It.Is<IReadOnlyList<string>>(l => l.Single() == File)),
                Times.Once);
        _autoMocker
            .Verify<IClipboardOperationsService>(m => m.CopyFilesAsync(
                    It.IsAny<IReadOnlyList<string>>()),
                Times.Never);
    }

    [Fact]
    public void TestCutWithoutSelectionDoesNothing()
    {
        _autoMocker
            .Setup<INodesSelectionService, IReadOnlyList<string>>(m => m.SelectedNodes)
            .Returns(Array.Empty<string>());

        var viewModel = _autoMocker.CreateInstance<ClipboardOperationsViewModel>();

        viewModel.CutToClipboardCommand.Execute(null);

        _autoMocker
            .Verify<IClipboardOperationsService>(m => m.CutFilesAsync(
                    It.IsAny<IReadOnlyList<string>>()),
                Times.Never);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, true)]
    public async Task TestCanPaste(bool canPaste, bool expected)
    {
        _autoMocker
            .Setup<IClipboardOperationsService, Task<bool>>(m => m.CanPasteAsync())
            .ReturnsAsync(canPaste);

        var viewModel = _autoMocker.CreateInstance<ClipboardOperationsViewModel>();

        var actual = await viewModel.CanPasteAsync();

        Assert.Equal(expected, actual);

        _autoMocker
            .Verify<IClipboardOperationsService, Task<bool>>(m => m.CanPasteAsync(),
                Times.Once);
    }

    [Fact]
    public void TestPasteCapturesDestinationBeforeAwaiting()
    {
        var destinations = new Queue<string>(new[] {Directory, "Changed"});
        _autoMocker
            .Setup<IDirectoryService, string>(m => m.SelectedDirectory)
            .Returns(() => destinations.Dequeue());

        var viewModel = _autoMocker.CreateInstance<ClipboardOperationsViewModel>();

        viewModel.PasteFromClipboardCommand.Execute(null);

        _autoMocker
            .Verify<IClipboardOperationsService>(m => m.PasteFilesAsync(Directory), Times.Once);
    }

    [Theory]
    [InlineData(false, false, true, true)]
    [InlineData(true, false, true, false)]
    [InlineData(false, true, true, false)]
    [InlineData(false, false, false, false)]
    public async Task TestShortcutsThrowWhenActivePanelStateForbidsThem(
        bool hasArchive, bool remoteShown, bool isOwnPanel, bool expectedAllowed)
    {
        var viewModelHolder = new ClipboardOperationsViewModel[1];
        var panel = new Mock<IFilesPanelViewModel>();
        panel.SetupGet(p => p.HasArchivePanel).Returns(hasArchive);
        panel.SetupGet(p => p.ClipboardOperationsViewModel)
            .Returns(() => isOwnPanel ? viewModelHolder[0] : Mock.Of<IClipboardOperationsViewModel>());

        var mediator = _autoMocker.GetMock<IFilesOperationsMediator>();
        mediator.SetupGet(m => m.ActiveFilesPanelViewModel).Returns(panel.Object);
        mediator.SetupGet(m => m.RemotePanelOwner).Returns(remoteShown ? panel.Object : null);
        mediator.SetupGet(m => m.RemotePanelViewModel)
            .Returns(remoteShown ? (FtpRemotePanelViewModel) RuntimeHelpers.GetUninitializedObject(
                typeof(FtpRemotePanelViewModel)) : null);
        _autoMocker
            .Setup<INodesSelectionService, IReadOnlyList<string>>(m => m.SelectedNodes)
            .Returns(new[] {File});
        _autoMocker
            .Setup<IDirectoryService, string>(m => m.SelectedDirectory)
            .Returns(Directory);

        var viewModel = _autoMocker.CreateInstance<ClipboardOperationsViewModel>();
        viewModelHolder[0] = viewModel;

        foreach (var command in new[]
                 {
                     viewModel.CopyToClipboardCommand, viewModel.CutToClipboardCommand,
                     viewModel.PasteFromClipboardCommand
                 })
        {
            var reactive = (ReactiveUI.Reactive.ReactiveCommand<System.Reactive.Unit, System.Reactive.Unit>) command;
            var reported = new TaskCompletionSource<Exception>(TaskCreationOptions.RunContinuationsAsynchronously);
            using var errors = reactive.ThrownExceptions.Subscribe(e => reported.TrySetResult(e));

            if (expectedAllowed)
            {
                await System.Reactive.Threading.Tasks.TaskObservableExtensions.ToTask(reactive.Execute());
                Assert.False(reported.Task.IsCompleted);
            }
            else
            {
                var thrown = await Assert.ThrowsAsync<InvalidOperationException>(() =>
                    System.Reactive.Threading.Tasks.TaskObservableExtensions.ToTask(reactive.Execute()));
                Assert.Same(thrown, await reported.Task.WaitAsync(TimeSpan.FromSeconds(5)));
            }
        }

        var times = expectedAllowed ? Times.Once() : Times.Never();
        _autoMocker.Verify<IClipboardOperationsService>(
            m => m.CopyFilesAsync(It.IsAny<IReadOnlyList<string>>()), times);
        _autoMocker.Verify<IClipboardOperationsService>(
            m => m.CutFilesAsync(It.IsAny<IReadOnlyList<string>>()), times);
        _autoMocker.Verify<IClipboardOperationsService>(
            m => m.PasteFilesAsync(Directory), times);
    }
    [Theory]
    [InlineData(typeof(System.IO.IOException))]
    [InlineData(typeof(InvalidOperationException))]
    public async Task TestPasteFailureIsSurfacedThroughCommand(Type exceptionType)
    {
        var expected = (Exception) Activator.CreateInstance(exceptionType, "blocked");
        _autoMocker
            .Setup<IDirectoryService, string>(m => m.SelectedDirectory)
            .Returns(Directory);
        _autoMocker
            .Setup<IClipboardOperationsService, Task<bool>>(m => m.PasteFilesAsync(Directory))
            .ThrowsAsync(expected);

        var viewModel = _autoMocker.CreateInstance<ClipboardOperationsViewModel>();
        var command = (ReactiveUI.Reactive.ReactiveCommand<System.Reactive.Unit, System.Reactive.Unit>)
            viewModel.PasteFromClipboardCommand;
        var thrown = new TaskCompletionSource<Exception>();
        using var subscription = command.ThrownExceptions.Subscribe(e => thrown.TrySetResult(e));

        command.Execute().Subscribe(_ => { }, _ => { });

        Assert.Same(expected, await thrown.Task.WaitAsync(TimeSpan.FromSeconds(5)));
    }
}