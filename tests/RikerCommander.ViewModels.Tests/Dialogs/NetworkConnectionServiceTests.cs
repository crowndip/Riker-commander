using System;
using RikerCommander.ViewModels.Implementations.Dialogs;
using Xunit;

namespace RikerCommander.ViewModels.Tests.Dialogs;

public class NetworkConnectionServiceTests
{
    [Fact]
    public void ParsesWindowsMappedAndUnletteredConnections()
    {
        const string output = @"Status       Local     Remote                    Network
-------------------------------------------------------------------------------
OK           Z:        \\server\team             Microsoft Windows Network
Disconnected           \\server\archive          Microsoft Windows Network
The command completed successfully.";

        var connections = NetworkConnectionService.ParseWindowsNetUse(output);

        Assert.Equal(2, connections.Count);
        Assert.Equal("Z:", connections[0].LocalName);
        Assert.Equal(@"\\server\team", connections[0].RemotePath);
        Assert.Equal(@"\\server\archive", connections[1].DisconnectTarget);
    }

    [Fact]
    public void ParsesOnlyNetworkLinuxMountsAndUnescapesPaths()
    {
        const string mounts = @"/dev/sda1 / ext4 rw 0 0
//server/team /mnt/Team\040Files cifs rw 0 0
host:/exports/shared /mnt/nfs nfs4 rw 0 0";

        var connections = NetworkConnectionService.ParseLinuxMounts(mounts);

        Assert.Equal(2, connections.Count);
        Assert.Contains(connections, item => item.LocalName == "/mnt/Team Files" && item.RemotePath == "//server/team");
        Assert.Contains(connections, item => item.Provider == "nfs4");
    }

    [Fact]
    public void ParsesMacNetworkMounts()
    {
        const string mounts = @"/dev/disk3s1 on / (apfs, local, journaled)
//user@server/team on /Volumes/team (smbfs, nodev, nosuid)";

        var connections = NetworkConnectionService.ParseMacMounts(mounts);

        var connection = Assert.Single(connections);
        Assert.Equal("/Volumes/team", connection.LocalName);
        Assert.Equal("//user@server/team", connection.RemotePath);
    }

    [Fact]
    public void ParsesGioNetworkMounts()
    {
        const string mounts = @"Drive(0): CD/DVD Drive
Mount(0): Team files on server -> smb://server/team/
Mount(1): Local image -> file:///tmp/image";

        var connections = NetworkConnectionService.ParseGioMounts(mounts);

        var connection = Assert.Single(connections);
        Assert.Equal("Team files on server", connection.LocalName);
        Assert.Equal("smb://server/team/", connection.DisconnectTarget);
    }

    [Fact]
    public void BuildsArgumentIsolatedWindowsConnectAndDisconnectCommands()
    {
        var connect = NetworkConnectionService.CreateConnectCommand(
            NetworkConnectionPlatform.Windows, "Z:", @"\\server\team files", true);
        var connection = new NetworkConnectionInfo("OK", "Z:", @"\\server\team files", "Windows", "Z:");
        var disconnect = NetworkConnectionService.CreateDisconnectCommand(
            NetworkConnectionPlatform.Windows, connection);

        Assert.Equal("net.exe", connect.FileName);
        Assert.Equal(new[] {"use", "Z:", @"\\server\team files", "/persistent:yes"}, connect.Arguments);
        Assert.Equal(new[] {"use", "Z:", "/delete", "/y"}, disconnect.Arguments);
    }

    [Fact]
    public void BuildsLinuxGioCommandsWithoutEmbeddingCredentials()
    {
        var connect = NetworkConnectionService.CreateConnectCommand(
            NetworkConnectionPlatform.Linux, string.Empty, "smb://server/team", false);
        var connection = new NetworkConnectionInfo("Connected", "Team share", "smb://server/team", "GIO", "smb://server/team");
        var disconnect = NetworkConnectionService.CreateDisconnectCommand(
            NetworkConnectionPlatform.Linux, connection);

        Assert.Equal("gio", connect.FileName);
        Assert.Equal(new[] {"mount", "smb://server/team"}, connect.Arguments);
        Assert.Equal(new[] {"mount", "-u", "smb://server/team"}, disconnect.Arguments);
        Assert.ThrowsAny<Exception>(() => NetworkConnectionService.CreateConnectCommand(
            NetworkConnectionPlatform.Linux, string.Empty, "smb://user:secret@server/team", false));
    }
}
