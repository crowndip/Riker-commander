using System;
using System.Reactive;
using System.Reactive.Linq;
using System.Reactive.Threading.Tasks;
using System.Threading.Tasks;
using Moq;
using Moq.AutoMock;
using ReactiveUI.Reactive;
using RikerCommander.Services.Abstractions;
using RikerCommander.Services.Abstractions.Archive;
using RikerCommander.ViewModels.Implementations.MainWindow.Operations;
using RikerCommander.ViewModels.Interfaces.MainWindow.FilePanels;
using RikerCommander.ViewModels.Services.Interfaces;
using Xunit;

namespace RikerCommander.ViewModels.Tests.Operations;

public class QuickOperationGuardTests
{
    [Theory]
    [InlineData("PackCommand", false)]
    [InlineData("PackCommand", true)]
    [InlineData("ExtractCommand", false)]
    [InlineData("ExtractCommand", true)]
    [InlineData("OpenTerminalCommand", false)]
    [InlineData("OpenTerminalCommand", true)]
    [InlineData("SearchCommand", false)]
    [InlineData("SearchCommand", true)]
    public async Task QuickActionDoesNotUseLocalContextBehindOverlay(string name, bool remote)
    {
        var mocks = new AutoMocker();
        var panel = new Mock<IFilesPanelViewModel>();
        panel.SetupGet(value => value.HasArchivePanel).Returns(!remote);
        mocks.Setup<IFilesOperationsMediator, IFilesPanelViewModel>(value => value.ActiveFilesPanelViewModel)
            .Returns(panel.Object);
        if (remote)
        {
            mocks.Setup<IFilesOperationsMediator, IFilesPanelViewModel>(value => value.RemotePanelOwner)
                .Returns(panel.Object);
        }
        var model = mocks.CreateInstance<TopOperationsViewModel>();
        var command = Assert.IsType<ReactiveCommand<Unit, Unit>>(typeof(TopOperationsViewModel).GetProperty(name).GetValue(model));
        var reported = new TaskCompletionSource<Exception>();
        using var errors = command.ThrownExceptions.Subscribe(error => reported.TrySetResult(error));

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(() => command.Execute().ToTask());

        Assert.Same(exception, await reported.Task.WaitAsync(TimeSpan.FromSeconds(5)));
        Assert.Contains("requires an active local file pane", exception.Message);
        mocks.GetMock<INodesSelectionService>().VerifyNoOtherCalls();
        mocks.GetMock<IArchiveService>().VerifyNoOtherCalls();
        mocks.GetMock<IDialogService>().VerifyNoOtherCalls();
        mocks.GetMock<ISystemDialogService>().VerifyNoOtherCalls();
        mocks.GetMock<ITerminalService>().VerifyNoOtherCalls();
    }
}
