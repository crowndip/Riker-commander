using System;
using System.Collections.Generic;
using System.Net;
using System.Reactive;
using System.Reactive.Linq;
using System.Reactive.Threading.Tasks;
using System.Threading.Tasks;
using Moq;
using Moq.AutoMock;
using ReactiveUI.Reactive;
using RikerCommander.Services.Abstractions;
using RikerCommander.Services.Abstractions.Operations;
using RikerCommander.ViewModels.Implementations.MainWindow;
using RikerCommander.ViewModels.Implementations.MainWindow.Operations;
using RikerCommander.ViewModels.Interfaces.MainWindow.FilePanels;
using RikerCommander.ViewModels.Services.Interfaces;
using Xunit;

namespace RikerCommander.ViewModels.Tests.Operations;

public class EditorAndLocalOperationGuardTests
{
    public static IEnumerable<object[]> BlockedOperations()
    {
        foreach (var command in new[]
                 {
                     "OpenInDefaultEditorCommand", "OpenInAssociatedApplicationCommand", "CopyCommand", "MoveCommand",
                     "CreateNewDirectoryCommand", "CreateNewFileCommand", "RemoveCommand", "MoveToTrashCommand"
                 })
        {
            yield return new object[] { command, false, false };
            yield return new object[] { command, true, false };
        }
        foreach (var command in new[] { "CopyCommand", "MoveCommand" })
        {
            yield return new object[] { command, false, true };
            yield return new object[] { command, true, true };
        }
    }

    [Theory]
    [MemberData(nameof(BlockedOperations))]
    public async Task OverlayPreventsHiddenLocalOperation(string commandName, bool remote, bool target)
    {
        var mocks = new AutoMocker();
        var active = new Mock<IFilesPanelViewModel>();
        var inactive = new Mock<IFilesPanelViewModel>();
        var overlay = target ? inactive : active;
        mocks.Setup<IFilesOperationsMediator, IFilesPanelViewModel>(value => value.ActiveFilesPanelViewModel)
            .Returns(active.Object);
        mocks.Setup<IFilesOperationsMediator, IFilesPanelViewModel>(value => value.InactiveFilesPanelViewModel)
            .Returns(inactive.Object);
        if (remote)
        {
            mocks.Setup<IFilesOperationsMediator, IFilesPanelViewModel>(value => value.RemotePanelOwner)
                .Returns(overlay.Object);
        }
        else
        {
            overlay.SetupGet(value => value.HasVirtualPanel).Returns(true);
        }
        var viewModel = mocks.CreateInstance<OperationsViewModel>();
        var command = Assert.IsType<ReactiveCommand<Unit, Unit>>(
            typeof(OperationsViewModel).GetProperty(commandName).GetValue(viewModel));
        var reported = new TaskCompletionSource<Exception>();
        using var subscription = command.ThrownExceptions.Subscribe(error => reported.TrySetResult(error));

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(
            () => command.Execute().ToTask());

        Assert.Same(exception, await reported.Task.WaitAsync(TimeSpan.FromSeconds(5)));
        Assert.Contains(target ? "cannot target" : "cannot run", exception.Message);
        AssertNoLocalOperations(mocks);
    }

    [Theory]
    [InlineData("CopyCommand", "Select a file to download.", 0)]
    [InlineData("CreateNewDirectoryCommand", null, 1)]
    [InlineData("RemoveCommand", "Select a remote file or empty directory to delete.", 0)]
    [InlineData("MoveToTrashCommand", "Select a remote file or empty directory to delete.", 0)]
    public async Task SupportedRemoteOperationDispatchesWithoutTouchingHiddenLocalFiles(
        string commandName, string expectedStatus, int expectedPrompts)
    {
        var mocks = new AutoMocker();
        var activations = 0;
        var prompts = 0;
        using var remote = CreateRemote(() => activations++, (_, _, _) =>
        {
            prompts++;
            return Task.FromResult<string>(null);
        });
        RegisterActiveRemote(mocks, remote);
        var viewModel = mocks.CreateInstance<OperationsViewModel>();
        var command = Assert.IsType<ReactiveCommand<Unit, Unit>>(
            typeof(OperationsViewModel).GetProperty(commandName).GetValue(viewModel));

        await command.Execute().ToTask();

        Assert.Equal(1, activations);
        Assert.Equal(expectedPrompts, prompts);
        Assert.Equal(expectedStatus, remote.StatusMessage);
        AssertNoLocalOperations(mocks);
    }

    [Fact]
    public async Task BusyRemoteCreateCommandDoesNotFallBackToLocalCreation()
    {
        var mocks = new AutoMocker();
        var prompts = 0;
        var completion = new TaskCompletionSource<string>();
        using var remote = CreateRemote(null, (_, _, _) =>
        {
            prompts++;
            return completion.Task;
        });
        RegisterActiveRemote(mocks, remote);
        var remoteCommand = Assert.IsType<ReactiveCommand<Unit, Unit>>(remote.CreateDirectoryCommand);
        var pending = remoteCommand.Execute().ToTask();
        var viewModel = mocks.CreateInstance<OperationsViewModel>();
        var command = Assert.IsType<ReactiveCommand<Unit, Unit>>(viewModel.CreateNewDirectoryCommand);

        await remoteCommand.Execute().ToTask();
        Assert.Equal(1, prompts);
        await command.Execute().ToTask();
        completion.SetResult(null);
        await pending;

        Assert.Equal(1, prompts);
        AssertNoLocalOperations(mocks);

        await remoteCommand.Execute().ToTask();
        Assert.Equal(2, prompts);
    }

    [Fact]
    public async Task RemoteDownloadRejectsArchiveTargetBeforeDispatch()
    {
        var mocks = new AutoMocker();
        var activations = 0;
        using var remote = CreateRemote(() => activations++, null);
        RegisterActiveRemote(mocks, remote);
        var inactive = new Mock<IFilesPanelViewModel>();
        inactive.SetupGet(panel => panel.HasVirtualPanel).Returns(true);
        mocks.Setup<IFilesOperationsMediator, IFilesPanelViewModel>(value => value.InactiveFilesPanelViewModel)
            .Returns(inactive.Object);
        var viewModel = mocks.CreateInstance<OperationsViewModel>();
        var command = Assert.IsType<ReactiveCommand<Unit, Unit>>(viewModel.CopyCommand);
        var reported = new TaskCompletionSource<Exception>();
        using var errors = command.ThrownExceptions.Subscribe(error => reported.TrySetResult(error));

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(() => command.Execute().ToTask());

        Assert.Same(exception, await reported.Task.WaitAsync(TimeSpan.FromSeconds(5)));
        Assert.Contains("cannot target", exception.Message);
        Assert.Equal(0, activations);
        AssertNoLocalOperations(mocks);
    }

    [Theory]
    [InlineData("OpenInDefaultEditorCommand", false)]
    [InlineData("OpenInAssociatedApplicationCommand", false)]
    [InlineData("MoveCommand", false)]
    [InlineData("CreateNewFileCommand", false)]
    [InlineData("CopyCommand", true)]
    [InlineData("MoveCommand", true)]
    public async Task UnsupportedRemoteOperationsStillRejectWithoutLocalFallback(string commandName, bool target)
    {
        var mocks = new AutoMocker();
        var activations = 0;
        using var remote = CreateRemote(() => activations++, null);
        RegisterActiveRemote(mocks, remote);
        if (target)
        {
            var owner = mocks.GetMock<IFilesOperationsMediator>().Object.RemotePanelOwner;
            mocks.Setup<IFilesOperationsMediator, IFilesPanelViewModel>(value => value.InactiveFilesPanelViewModel)
                .Returns(owner);
            mocks.Setup<IFilesOperationsMediator, IFilesPanelViewModel>(value => value.ActiveFilesPanelViewModel)
                .Returns(new Mock<IFilesPanelViewModel>().Object);
        }
        var viewModel = mocks.CreateInstance<OperationsViewModel>();
        var command = Assert.IsType<ReactiveCommand<Unit, Unit>>(
            typeof(OperationsViewModel).GetProperty(commandName).GetValue(viewModel));
        var reported = new TaskCompletionSource<Exception>();
        using var errors = command.ThrownExceptions.Subscribe(error => reported.TrySetResult(error));

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(() => command.Execute().ToTask());

        Assert.Same(exception, await reported.Task.WaitAsync(TimeSpan.FromSeconds(5)));
        Assert.Contains(target ? "cannot target" : "cannot run", exception.Message);
        Assert.Equal(0, activations);
        AssertNoLocalOperations(mocks);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task EditAndDesktopOpenDispatchToSeparateServices(bool associated)
    {
        var mocks = new AutoMocker();
        var paths = new[] { "one.txt", "two.xml" };
        mocks.Setup<INodesSelectionService, IReadOnlyList<string>>(value => value.SelectedNodes).Returns(paths);
        var viewModel = mocks.CreateInstance<OperationsViewModel>();
        var command = Assert.IsType<ReactiveCommand<Unit, Unit>>(associated
            ? viewModel.OpenInAssociatedApplicationCommand : viewModel.OpenInDefaultEditorCommand);

        await command.Execute().ToTask();

        if (associated)
        {
            mocks.GetMock<ITextEditorService>().Verify(value => value.OpenAssociatedFiles(paths), Times.Once);
        }
        else
        {
            mocks.GetMock<ITextEditorService>().Verify(value => value.OpenFiles(paths), Times.Once);
        }
        mocks.GetMock<ITextEditorService>().VerifyNoOtherCalls();
        mocks.GetMock<IOperationsService>().VerifyNoOtherCalls();
    }

    private static FtpRemotePanelViewModel CreateRemote(Action activate,
        Func<string, string, string, Task<string>> prompt) =>
        new(new Uri("ftp://example.invalid/"), new NetworkCredential("user", "password"), null,
            null, null, prompt, null, activate, false, null, null, null);

    private static void RegisterActiveRemote(AutoMocker mocks, FtpRemotePanelViewModel remote)
    {
        var active = new Mock<IFilesPanelViewModel>().Object;
        mocks.Setup<IFilesOperationsMediator, IFilesPanelViewModel>(value => value.ActiveFilesPanelViewModel)
            .Returns(active);
        mocks.Setup<IFilesOperationsMediator, IFilesPanelViewModel>(value => value.RemotePanelOwner)
            .Returns(active);
        mocks.Setup<IFilesOperationsMediator, FtpRemotePanelViewModel>(value => value.RemotePanelViewModel)
            .Returns(remote);
    }

    private static void AssertNoLocalOperations(AutoMocker mocks)
    {
        mocks.GetMock<IOperationsService>().VerifyNoOtherCalls();
        mocks.GetMock<ITextEditorService>().VerifyNoOtherCalls();
        mocks.GetMock<ITrashCanService>().VerifyNoOtherCalls();
        mocks.GetMock<IDialogService>().VerifyNoOtherCalls();
        mocks.GetMock<INodesSelectionService>().VerifyNoOtherCalls();
        mocks.GetMock<IDirectoryService>().VerifyNoOtherCalls();
    }
}
