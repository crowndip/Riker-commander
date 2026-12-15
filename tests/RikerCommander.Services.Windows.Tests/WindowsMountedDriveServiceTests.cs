using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using RikerCommander.Services.Environment.Interfaces;
using RikerCommander.Services.Environment.Models;
using Moq;
using Moq.AutoMock;
using Xunit;

namespace RikerCommander.Services.Windows.Tests;

public class WindowsMountedDriveServiceTests
{
    private readonly AutoMocker _autoMocker;

    public WindowsMountedDriveServiceTests()
    {
        _autoMocker = new AutoMocker();
    }

    [Fact]
    public void ConstructionDoesNotQueryDrivesAndRefreshUsesOnlyPaneScope()
    {
        var folders = new[] { "C:\\left", "D:\\right" };
        _autoMocker.Setup<IEnvironmentDriveService, IReadOnlyList<DriveInfo>>(service => service.GetMountedDrives(folders))
            .Returns(new[]
            {
                new DriveInfo { RootDirectory = "C:\\", Name = "C:\\", DriveType = System.IO.DriveType.Fixed, TotalSpaceBytes = 100, FreeSpaceBytes = 50 },
                new DriveInfo { RootDirectory = "Z:\\", Name = "Z:\\", HasSpaceInformation = false }
            });

        var service = _autoMocker.CreateInstance<WindowsMountedDriveService>();
        Assert.Empty(service.MountedDrives);
        _autoMocker.GetMock<IEnvironmentDriveService>().VerifyNoOtherCalls();

        service.ReloadMountedDrives(folders);

        Assert.Collection(service.MountedDrives,
            drive =>
            {
                Assert.Equal("C:\\", drive.RootDirectory);
                Assert.True(drive.HasSpaceInformation);
                Assert.Equal(50, drive.FreeSpaceBytes);
            },
            drive =>
            {
                Assert.Equal("Z:\\", drive.RootDirectory);
                Assert.False(drive.HasSpaceInformation);
            });
        _autoMocker.Verify<IEnvironmentDriveService, IReadOnlyList<DriveInfo>>(model => model.GetMountedDrives(folders), Times.Once);
        _autoMocker.Verify<IEnvironmentDriveService, IReadOnlyList<DriveInfo>>(model => model.GetMountedDrives(), Times.Never);
    }

    [Fact]
    public void FileOperationsCanResolveTheirDriveBeforeDriveBarInitialization()
    {
        const string filePath = "C:\\work\\item.txt";
        _autoMocker.Setup<IEnvironmentDriveService, IReadOnlyList<DriveInfo>>(model => model.GetMountedDrives(
                It.Is<IReadOnlyCollection<string>>(paths => paths.Count == 1 && paths.Contains(filePath))))
            .Returns(new[]
            {
                new DriveInfo { RootDirectory = "C:\\", Name = "C:\\", DriveType = System.IO.DriveType.Fixed, TotalSpaceBytes = 100 }
            });
        var service = _autoMocker.CreateInstance<WindowsMountedDriveService>();

        Assert.Equal("C:\\", service.GetFileDrive(filePath).RootDirectory);
        Assert.Equal("C:\\", service.GetFileDrive(filePath).RootDirectory);
        _autoMocker.Verify<IEnvironmentDriveService, IReadOnlyList<DriveInfo>>(model => model.GetMountedDrives(
            It.Is<IReadOnlyCollection<string>>(paths => paths.Count == 1 && paths.Contains(filePath))), Times.Once);
        _autoMocker.Verify<IEnvironmentDriveService, IReadOnlyList<DriveInfo>>(model => model.GetMountedDrives(), Times.Never);
    }

    [Theory]
    [InlineData("D", "mountvol", "D /p")]
    [InlineData("E", "mountvol", "E /p")]
    [InlineData("Z", "mountvol", "Z /p")]
    public void TestUnmount(string rootDirectory, string command, string arguments)
    {
        _autoMocker
            .Setup<IEnvironmentDriveService, IReadOnlyList<DriveInfo>>(m => m.GetMountedDrives())
            .Returns(Array.Empty<DriveInfo>());
        _autoMocker
            .Setup<IProcessService>(m => m.Run(command, arguments))
            .Verifiable();

        var service = _autoMocker.CreateInstance<WindowsMountedDriveService>();
        service.Unmount(rootDirectory);

        _autoMocker
            .Verify<IProcessService>(m => m.Run(command, arguments), Times.Once);
    }

    [Fact]
    public async Task TestEject()
    {
        _autoMocker
            .Setup<IEnvironmentDriveService, IReadOnlyList<DriveInfo>>(m => m.GetMountedDrives())
            .Returns(Array.Empty<DriveInfo>());

        var service = _autoMocker.CreateInstance<WindowsMountedDriveService>();
        Task EjectAsync() => service.EjectAsync("C");

        await Assert.ThrowsAsync<NotSupportedException>(EjectAsync);
    }
}