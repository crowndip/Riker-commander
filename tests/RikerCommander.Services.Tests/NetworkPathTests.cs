using System;
using System.IO;
using Moq;
using RikerCommander.Services.Environment.Implementations;
using RikerCommander.Services.Environment.Interfaces;
using Xunit;

namespace RikerCommander.Services.Tests;

public class NetworkPathTests
{
    [Fact]
    public void PathServiceDelegatesNetworkConversion()
    {
        var environment = new Mock<IEnvironmentPathService>(MockBehavior.Strict);
        environment.Setup(service => service.GetNetworkPath(@"Z:\folder\file.txt"))
            .Returns(@"\\server\share\folder\file.txt");

        var actual = new PathService(environment.Object).GetNetworkPath(@"Z:\folder\file.txt");

        Assert.Equal(@"\\server\share\folder\file.txt", actual);
        environment.Verify(service => service.GetNetworkPath(@"Z:\folder\file.txt"), Times.Once());
    }

    [Theory]
    [InlineData(@"\\server\share\file.txt")]
    [InlineData(@"\\server\share\folder with spaces\file.txt")]
    public void ExistingUncPathsArePreservedWithoutNetworkAccess(string path)
    {
        Assert.Equal(path, new EnvironmentPathService().GetNetworkPath(path));
    }

    [Fact]
    public void NativeConversionPreservesUnmappedSystemPath()
    {
        var directory = OperatingSystem.IsWindows() ? System.Environment.SystemDirectory : Path.GetTempPath();
        var path = Path.Combine(directory, "riker-network-path-nonexistent.txt");

        Assert.Equal(path, new EnvironmentPathService().GetNetworkPath(path));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" ")]
    public void InvalidPathsFailExplicitly(string path)
    {
        Assert.ThrowsAny<ArgumentException>(() => new EnvironmentPathService().GetNetworkPath(path));
    }
}
