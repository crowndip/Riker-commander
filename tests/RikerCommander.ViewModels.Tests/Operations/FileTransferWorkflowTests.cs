using System;
using System.Collections.Generic;
using System.IO;
using System.Reactive;
using System.Reactive.Linq;
using System.Reactive.Threading.Tasks;
using System.Threading.Tasks;
using Moq;
using Moq.AutoMock;
using ReactiveUI.Reactive;
using RikerCommander.Services.Abstractions;
using RikerCommander.Services.Abstractions.Models.Enums;
using RikerCommander.Services.Abstractions.Operations;
using RikerCommander.ViewModels.Implementations.Dialogs;
using RikerCommander.ViewModels.Implementations.Dialogs.NavigationParameters;
using RikerCommander.ViewModels.Implementations.Dialogs.Results;
using RikerCommander.ViewModels.Implementations.MainWindow.Operations;
using RikerCommander.ViewModels.Interfaces.MainWindow.FilePanels;
using RikerCommander.ViewModels.Interfaces.MainWindow.FilePanels.Nodes;
using RikerCommander.ViewModels.Services.Interfaces;
using Xunit;

namespace RikerCommander.ViewModels.Tests.Operations;

public class FileTransferWorkflowTests
{
    private readonly AutoMocker _mocks = new();
    private readonly Mock<IFilesPanelViewModel> _source = new();
    private readonly Mock<IFilesPanelViewModel> _target = new();
    private readonly TaskCompletionSource<FileTransferDialogResult> _answer = new();
    private readonly string _sourcePath = Path.Combine(Path.GetTempPath(), "source", "original.txt");
    private FileTransferNavigationParameter _parameter;

    public FileTransferWorkflowTests()
    {
        _source.SetupGet(panel => panel.CurrentDirectory).Returns(Path.GetDirectoryName(_sourcePath));
        _mocks.Setup<IFilesOperationsMediator, IFilesPanelViewModel>(m => m.ActiveFilesPanelViewModel).Returns(_source.Object);
        _mocks.Setup<IFilesOperationsMediator, IFilesPanelViewModel>(m => m.InactiveFilesPanelViewModel).Returns(_target.Object);
        _mocks.Setup<IFilesOperationsMediator, string>(m => m.OutputDirectory).Returns(Path.Combine(Path.GetTempPath(), "target"));
        _mocks.Setup<INodesSelectionService, IReadOnlyList<string>>(m => m.SelectedNodes).Returns(new[] {_sourcePath});
        _mocks.Setup<IDialogService, Task<FileTransferDialogResult>>(m =>
                m.ShowDialogAsync<FileTransferDialogResult, FileTransferNavigationParameter>(
                    nameof(FileTransferDialogViewModel), It.IsAny<FileTransferNavigationParameter>()))
            .Callback<string, FileTransferNavigationParameter>((_, parameter) => _parameter = parameter)
            .Returns(_answer.Task);
        _mocks.Setup<IOperationsService, Task<bool>>(m => m.CopyAsync(It.IsAny<IReadOnlyDictionary<string, string>>(), It.IsAny<TransferConflictPolicy>())).ReturnsAsync(true);
        _mocks.Setup<IOperationsService, Task<bool>>(m => m.MoveAsync(It.IsAny<IReadOnlyDictionary<string, string>>(), It.IsAny<TransferConflictPolicy>())).ReturnsAsync(true);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task NothingTransfersBeforeConfirmationAndCancelHasNoSideEffects(bool move)
    {
        var pending = Command(move).Execute().ToTask();
        Assert.NotNull(_parameter);
        _mocks.GetMock<IOperationsService>().VerifyNoOtherCalls();
        _answer.SetResult(null);

        await pending;

        _mocks.GetMock<IOperationsService>().VerifyNoOtherCalls();
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task SwitchingPanesDuringPromptDoesNotRetargetTransfer(bool move)
    {
        var selected = new[] {_sourcePath};
        _mocks.Setup<INodesSelectionService, IReadOnlyList<string>>(m => m.SelectedNodes).Returns(selected);
        var pending = Command(move).Execute().ToTask();
        Assert.Equal(Path.GetDirectoryName(_sourcePath), _parameter.SourceDirectory);
        Assert.Equal(Path.Combine(Path.GetTempPath(), "target"), _parameter.DestinationDirectory);
        selected[0] = "different-selection";
        _mocks.Setup<IFilesOperationsMediator, IFilesPanelViewModel>(m => m.ActiveFilesPanelViewModel).Returns(_target.Object);
        _mocks.Setup<IFilesOperationsMediator, IFilesPanelViewModel>(m => m.InactiveFilesPanelViewModel).Returns(_source.Object);
        _mocks.Setup<IFilesOperationsMediator, string>(m => m.OutputDirectory).Returns("different-target");
        var destinations = new FileTransferDialogResult(new Dictionary<string, string>
            {[_sourcePath] = Path.Combine(_parameter.DestinationDirectory, "renamed.txt")});
        _answer.SetResult(destinations);

        await pending;

        Assert.Equal(_sourcePath, Assert.Single(_parameter.Sources));
        _mocks.Verify<IOperationsService>(m => m.CopyAsync(destinations.Destinations, TransferConflictPolicy.Ask), move ? Times.Never() : Times.Once());
        _mocks.Verify<IOperationsService>(m => m.MoveAsync(destinations.Destinations, TransferConflictPolicy.Ask), move ? Times.Once() : Times.Never());
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public async Task RechecksCapturedPanesAfterPrompt(bool move, bool remote)
    {
        var command = Command(move);
        var reported = new TaskCompletionSource<Exception>();
        using var errors = command.ThrownExceptions.Subscribe(error => reported.TrySetResult(error));
        var pending = command.Execute().ToTask();
        if (remote)
        {
            _mocks.Setup<IFilesOperationsMediator, IFilesPanelViewModel>(m => m.RemotePanelOwner).Returns(_source.Object);
        }
        else
        {
            _target.SetupGet(panel => panel.HasArchivePanel).Returns(true);
        }
        _answer.SetResult(new FileTransferDialogResult(new Dictionary<string, string> {[_sourcePath] = "destination"}));

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(() => pending);

        Assert.Same(exception, await reported.Task.WaitAsync(TimeSpan.FromSeconds(5)));
        _mocks.GetMock<IOperationsService>().VerifyNoOtherCalls();
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task FocusedFileIsUsedOnlyWhenNoFilesAreMarked(bool parent)
    {
        var node = new Mock<IDirectoryViewModel>();
        node.SetupGet(item => item.FullPath).Returns(_sourcePath);
        node.SetupGet(item => item.IsParentDirectory).Returns(parent);
        _source.SetupGet(panel => panel.FocusedNode).Returns(node.Object);
        _mocks.Setup<INodesSelectionService, IReadOnlyList<string>>(m => m.SelectedNodes).Returns(Array.Empty<string>());
        var pending = Command(false).Execute().ToTask();
        if (parent)
        {
            Assert.Null(_parameter);
        }
        else
        {
            Assert.Equal(_sourcePath, Assert.Single(_parameter.Sources));
            _answer.SetResult(null);
        }

        await pending;

        _mocks.GetMock<IOperationsService>().VerifyNoOtherCalls();
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task UnsuccessfulQueuedTransferIsReportedInsteadOfAppearingSuccessful(bool move)
    {
        _mocks.Setup<IOperationsService, Task<bool>>(m => m.CopyAsync(It.IsAny<IReadOnlyDictionary<string, string>>(), It.IsAny<TransferConflictPolicy>())).ReturnsAsync(false);
        _mocks.Setup<IOperationsService, Task<bool>>(m => m.MoveAsync(It.IsAny<IReadOnlyDictionary<string, string>>(), It.IsAny<TransferConflictPolicy>())).ReturnsAsync(false);
        var command = Command(move);
        var reported = new TaskCompletionSource<Exception>();
        using var errors = command.ThrownExceptions.Subscribe(error => reported.TrySetResult(error));
        var pending = command.Execute().ToTask();
        _answer.SetResult(new FileTransferDialogResult(new Dictionary<string, string> {[_sourcePath] = "destination"}));

        var exception = await Assert.ThrowsAsync<IOException>(() => pending);

        Assert.Contains("transfer manager", exception.Message);
        Assert.Same(exception, await reported.Task.WaitAsync(TimeSpan.FromSeconds(5)));
    }

    private ReactiveCommand<Unit, Unit> Command(bool move)
    {
        var vm = _mocks.CreateInstance<OperationsViewModel>();
        return (ReactiveCommand<Unit, Unit>) (move ? vm.MoveCommand : vm.CopyCommand);
    }
}
