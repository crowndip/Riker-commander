using Moq;
using RikerCommander.Services.Abstractions;
using RikerCommander.ViewModels.Implementations.Dialogs;
using RikerCommander.ViewModels.Implementations.Dialogs.NavigationParameters;
using Xunit;

namespace RikerCommander.ViewModels.Tests.Dialogs;

public class NetworkConnectionsDialogViewModelTests
{
    [Fact]
    public void DisconnectOnlyModeHidesConnectAndBrowseControls()
    {
        var viewModel = new NetworkConnectionsDialogViewModel(Mock.Of<IResourceOpeningService>());

        viewModel.Activate(new NetworkConnectionsNavigationParameter(disconnectOnly: true));

        Assert.True(viewModel.IsDisconnectOnly);
        Assert.Equal("Disconnect Network Drives", viewModel.DialogTitle);
        Assert.False(viewModel.ShowConnectionInput);
        Assert.False(viewModel.ShowConnectButton);
        Assert.False(viewModel.ShowBrowseButtons);
        Assert.Contains("Select an active", viewModel.PlatformHelp);
    }

    [Fact]
    public void DefaultModeRetainsConnectAndBrowseControls()
    {
        var viewModel = new NetworkConnectionsDialogViewModel(Mock.Of<IResourceOpeningService>());

        Assert.False(viewModel.IsDisconnectOnly);
        Assert.Equal("Network Connections", viewModel.DialogTitle);
        Assert.True(viewModel.ShowConnectionInput);
        Assert.True(viewModel.ShowConnectButton);
        Assert.True(viewModel.ShowBrowseButtons);
    }
}
