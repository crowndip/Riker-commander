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
    [Theory]
    [InlineData("a.zip", true)]
    [InlineData("A.7Z", true)]
    [InlineData("archive.tar", true)]
    [InlineData("archive.tar.gz", true)]
    [InlineData("archive.tar.bz2", true)]
    [InlineData("archive.tar.xz", true)]
    [InlineData("library.jar", true)]
    [InlineData("package.nupkg", true)]
    [InlineData("comic.cbz", true)]
    [InlineData("backup.rar", true)]
    [InlineData("a.txt", false)]
    [InlineData("a.db", false)]
    public void CanBrowse_UsesConfiguredArchiveService(string path, bool expected)
    {
        var archiveService = new Mock<IArchiveService>();
        archiveService.Setup(service => service.CheckIfNodeIsArchive(path)).Returns(expected);
        var provider = new ArchiveVirtualPanelProvider(archiveService.Object, NullLogger.Instance);

        Assert.Equal(expected, provider.CanBrowse(path));
    }

    [Fact]
    public void Create_ReturnsArchivePanelForPath()
    {
        var context = new VirtualPanelContext(() => { }, () => "out", null, null);
        var archiveService = new Mock<IArchiveService>();
        var provider = new ArchiveVirtualPanelProvider(archiveService.Object, NullLogger.Instance);

        var panel = provider.Create("a.zip", context);

        Assert.Equal("a.zip", Assert.IsType<ArchivePanelViewModel>(panel).ArchivePath);
    }
}
