using System.Reactive;
using System.Reactive.Threading.Tasks;
using System.Threading.Tasks;
using Moq;
using ReactiveUI.Reactive;
using RikerCommander.Services.Abstractions;
using RikerCommander.ViewModels.Implementations.Dialogs;
using RikerCommander.ViewModels.Interfaces.MainWindow.FilePanels;
using RikerCommander.ViewModels.Services.Interfaces;
using Xunit;

namespace RikerCommander.ViewModels.Tests.Dialogs;

public class NetworkNeighborhoodDialogViewModelTests
{
    [Fact]
    public void ParseServersExtractsComputerNamesAndDescriptions()
    {
        const string output = @"
Shared resources at WORKGROUP

Server Name            Remark
-------------------------------------------------------------------------------
\\FILES01              Department file server
\\PRINT01              Office printer host
The command completed successfully.";

        var servers = NetworkNeighborhoodDialogViewModel.ParseServers(output);

        Assert.Collection(servers,
            server =>
            {
                Assert.Equal("FILES01", server.Name);
                Assert.Equal("Department file server", server.Comment);
            },
            server =>
            {
                Assert.Equal("PRINT01", server.Name);
                Assert.Equal("Office printer host", server.Comment);
            });
    }

    [Fact]
    public void ParseSharesReturnsBrowsableDiskSharesAsUncPaths()
    {
        const string output = @"
Shared resources at \\FILES01

Share name   Type  Used as  Comment
-----------------------------------
Public       Disk           Shared files
IPC$         IPC            Remote IPC
Archive$     Disk           Hidden archive
The command completed successfully.";

        var shares = NetworkNeighborhoodDialogViewModel.ParseShares("FILES01", output);

        Assert.Collection(shares,
            share =>
            {
                Assert.Equal("Archive$", share.Name);
                Assert.Equal("Disk", share.Type);
                Assert.Equal("Hidden archive", share.Comment);
                Assert.Equal(@"\\FILES01\Archive$", share.NetworkPath);
            },
            share =>
            {
                Assert.Equal("Public", share.Name);
                Assert.Equal(@"\\FILES01\Public", share.NetworkPath);
                Assert.Equal("Shared files", share.Comment);
            });
    }

    [Fact]
    public void ParseSharesRejectsInvalidServerName()
    {
        Assert.Throws<System.InvalidOperationException>(() =>
            NetworkNeighborhoodDialogViewModel.ParseShares("server /all", "Public Disk"));
    }

    [Theory]
    [InlineData("Public", true)]
    [InlineData("Archive$", true)]
    [InlineData("..", false)]
    [InlineData("../outside", false)]
    [InlineData(@"\\server\share", false)]
    [InlineData("Bad*Name", false)]
    public void TryParseShareNameAcceptsSingleShareComponentsOnly(string value, bool expected)
    {
        Assert.Equal(expected, NetworkNeighborhoodDialogViewModel.TryParseShareName(value, out _));
    }

    [Fact]
    public void BrowseManualShareOpensDirectUncForKnownShare()
    {
        var resourceOpening = new Mock<IResourceOpeningService>();
        var viewModel = new NetworkNeighborhoodDialogViewModel(resourceOpening.Object)
        {
            ServerName = "FILES01",
            ShareName = "Archive$"
        };

        viewModel.BrowseManualShareCommand.Execute(null);

        resourceOpening.Verify(service => service.Open(@"\\FILES01\Archive$"), Times.Once);
    }

    [Fact]
    public void BrowseManualShareRejectsInvalidServerAndShareWithoutOpening()
    {
        var resourceOpening = new Mock<IResourceOpeningService>();
        var viewModel = new NetworkNeighborhoodDialogViewModel(resourceOpening.Object)
        {
            ServerName = "server /all",
            ShareName = "share"
        };

        viewModel.BrowseManualShareCommand.Execute(null);
        viewModel.ServerName = "FILES01";
        viewModel.ShareName = "../share";
        viewModel.BrowseManualShareCommand.Execute(null);

        resourceOpening.Verify(service => service.Open(It.IsAny<string>()), Times.Never);
    }

    [Fact]
    public void BrowseSelectedShareNavigatesTheActivePane()
    {
        var panel = new Mock<IFilesPanelViewModel>();
        var mediator = new Mock<IFilesOperationsMediator>();
        mediator.SetupGet(value => value.ActiveFilesPanelViewModel).Returns(panel.Object);
        var viewModel = new NetworkNeighborhoodDialogViewModel(
            Mock.Of<IResourceOpeningService>(), mediator.Object)
        {
            SelectedShare = new NetworkNeighborhoodShareInfo(
                "Public", "Disk", string.Empty, @"\\FILES01\Public")
        };

        viewModel.BrowseShareCommand.Execute(null);

        panel.VerifySet(value => value.CurrentDirectory = @"\\FILES01\Public", Times.Once);
    }

    [Fact]
    public void ManualShareCommandNavigatesTheActivePaneWithoutEnumeration()
    {
        var panel = new Mock<IFilesPanelViewModel>();
        var mediator = new Mock<IFilesOperationsMediator>();
        mediator.SetupGet(value => value.ActiveFilesPanelViewModel).Returns(panel.Object);
        var viewModel = new NetworkNeighborhoodDialogViewModel(
            Mock.Of<IResourceOpeningService>(), mediator.Object)
        {
            ServerName = "FILES01",
            ShareName = "Archive$"
        };

        viewModel.OpenManualShareInActivePanelCommand.Execute(null);

        panel.VerifySet(value => value.CurrentDirectory = @"\\FILES01\Archive$", Times.Once);
    }

    [Fact]
    public async Task NetworkConnectionManagerBrowseCommandOpensNeighborhoodDialog()
    {
        var dialogService = new Mock<IDialogService>(MockBehavior.Strict);
        dialogService.Setup(service => service.ShowDialogAsync(nameof(NetworkNeighborhoodDialogViewModel)))
            .Returns(Task.CompletedTask);
        var resourceOpening = new Mock<IResourceOpeningService>();
        var viewModel = new NetworkConnectionsDialogViewModel(resourceOpening.Object, dialogService.Object);

        await ((ReactiveCommand<Unit, Unit>)viewModel.BrowseNetworkCommand).Execute().ToTask();

        dialogService.Verify(service => service.ShowDialogAsync(nameof(NetworkNeighborhoodDialogViewModel)), Times.Once);
    }
}
