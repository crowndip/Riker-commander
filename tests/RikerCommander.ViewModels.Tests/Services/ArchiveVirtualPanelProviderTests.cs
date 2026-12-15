using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using RikerCommander.Services.Abstractions.Archive;
using RikerCommander.ViewModels.Implementations.MainWindow;
using RikerCommander.ViewModels.Services.Implementations;
using RikerCommander.ViewModels.Services.Interfaces;
using Xunit;

namespace RikerCommander.ViewModels.Tests.Services;

public class ArchiveVirtualPanelProviderTests
{
    private readonly ArchiveVirtualPanelProvider _provider =
        new(new Mock<IArchiveService>().Object, NullLogger.Instance);

    [Theory]
    [InlineData("a.zip", true)]
    [InlineData("A.7Z", true)]
    [InlineData("a.txt", false)]
    [InlineData("a.db", false)]
    public void CanBrowse_MatchesSupportedArchiveExtensions(string path, bool expected) =>
        Assert.Equal(expected, _provider.CanBrowse(path));

    [Fact]
    public void Create_ReturnsArchivePanelForPath()
    {
        var context = new VirtualPanelContext(() => { }, () => "out", null, null);

        var panel = _provider.Create("a.zip", context);

        Assert.Equal("a.zip", Assert.IsType<ArchivePanelViewModel>(panel).ArchivePath);
    }
}
