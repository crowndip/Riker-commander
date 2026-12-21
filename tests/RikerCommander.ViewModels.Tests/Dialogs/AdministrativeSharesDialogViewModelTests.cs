using System.IO;
using Moq;
using RikerCommander.Services.Abstractions;
using RikerCommander.ViewModels.Implementations.Dialogs;
using RikerCommander.ViewModels.Interfaces.MainWindow.FilePanels;
using RikerCommander.ViewModels.Services.Interfaces;
using Xunit;

namespace RikerCommander.ViewModels.Tests.Dialogs;

public class AdministrativeSharesDialogViewModelTests
{
    [Theory]
    [InlineData("server", true)]
    [InlineData("files.example.com", true)]
    [InlineData("192.168.1.25", true)]
    [InlineData("\\\\server", true)]
    [InlineData("", false)]
    [InlineData("server\\share", false)]
    [InlineData("server /all", false)]
    [InlineData("-server", false)]
    public void TryParseServerNameAcceptsHostsAndRejectsArgumentInjection(string value, bool expected)
    {
        Assert.Equal(expected, AdministrativeSharesDialogViewModel.TryParseServerName(value, out _));
    }

    [Fact]
    public void ParseSharesReturnsOnlyHiddenAdministrativeSharesAsUncPaths()
    {
        const string output = @"
Shared resources at \\files.example.com

Share name  Type  Used as  Comment
----------------------------------
C$          Disk           Default share
ADMIN$      Disk           Remote Admin
IPC$        IPC             Remote IPC
Public      Disk

The command completed successfully.";

        var shares = AdministrativeSharesDialogViewModel.ParseShares("files.example.com", output);

        Assert.Collection(shares,
            share =>
            {
                Assert.Equal("ADMIN$", share.Name);
                Assert.Equal("Disk", share.Type);
                Assert.Equal("Remote Admin", share.Comment);
                Assert.Equal(@"\\files.example.com\ADMIN$", share.NetworkPath);
            },
            share =>
            {
                Assert.Equal("C$", share.Name);
                Assert.Equal("Disk", share.Type);
                Assert.Equal("Default share", share.Comment);
            },
            share =>
            {
                Assert.Equal("IPC$", share.Name);
                Assert.Equal("IPC", share.Type);
                Assert.Equal("Remote IPC", share.Comment);
            });
    }

    [Fact]
    public void ParseSharesRejectsInvalidServerName()
    {
        Assert.Throws<InvalidDataException>(() =>
            AdministrativeSharesDialogViewModel.ParseShares("server /all", "C$ Disk"));
    }

    [Fact]
    public void BrowseCommandNavigatesAdministrativeShareInsideTheActivePane()
    {
        var panel = new Mock<IFilesPanelViewModel>();
        var mediator = new Mock<IFilesOperationsMediator>();
        mediator.SetupGet(value => value.ActiveFilesPanelViewModel).Returns(panel.Object);
        var viewModel = new AdministrativeSharesDialogViewModel(
            Mock.Of<IResourceOpeningService>(), mediator.Object)
        {
            SelectedShare = new AdministrativeShareInfo(
                "ADMIN$", "Disk", "Remote Admin", @"\\FILES01\ADMIN$")
        };

        viewModel.BrowseCommand.Execute(null);

        panel.VerifySet(value => value.CurrentDirectory = @"\\FILES01\ADMIN$", Times.Once);
    }
}
