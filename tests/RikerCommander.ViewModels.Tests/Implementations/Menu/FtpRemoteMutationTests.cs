using System;
using System.IO;
using System.Net;
using System.Threading.Tasks;
using RikerCommander.ViewModels.Implementations.MainWindow;
using RikerCommander.ViewModels.Implementations.Menu;
using Xunit;

namespace RikerCommander.ViewModels.Tests.Implementations.Menu;

public sealed class FtpRemoteMutationTests
{
    [Fact]
    public void MutationPlannerValidatesNamesAndAllocatesCollisionFreeUploads()
    {
        var entries = new[]
        {
            new FtpRemoteEntry("report.txt", false, 12, null),
            new FtpRemoteEntry("report (1).txt", false, 14, null),
            new FtpRemoteEntry("Folder", true, null, null)
        };

        Assert.Equal("report (2).txt", RemoteMutationPlanner.GetUniqueName(entries, "report.txt"));
        Assert.Equal("fresh.txt", RemoteMutationPlanner.GetUniqueName(entries, "fresh.txt"));
        Assert.Throws<IOException>(() => RemoteMutationPlanner.EnsureNameAvailable(entries, "folder"));
        Assert.Throws<InvalidDataException>(() => RemoteMutationPlanner.NormalizeEntryName("../escape"));
        Assert.Throws<InvalidDataException>(() => RemoteMutationPlanner.NormalizeEntryName("bad/name"));
    }

    [Fact]
    public async Task ManagedClientMutationApiWorksWithPortProvider()
    {
        var root = Path.Combine(Path.GetTempPath(), "riker-remote-mutation-" + Guid.NewGuid().ToString("N"));
        var local = Path.Combine(Path.GetTempPath(), "riker-remote-local-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        Directory.CreateDirectory(local);
        try
        {
            var code = PortConnectionProtocol.GenerateAccessCode();
            await using var server = new PortConnectionServer(root, 0, code);
            await server.StartAsync();
            var rootUri = PortConnectionProtocol.CreateUri("127.0.0.1", server.Port);
            var credential = new NetworkCredential("port-session", code);

            var source = Path.Combine(local, "source.txt");
            await File.WriteAllTextAsync(source, "remote mutation");
            var uploaded = FtpRemoteClient.GetChildUri(rootUri, "uploaded.txt", false);
            await FtpRemoteClient.UploadFileAsync(uploaded, source, credential);
            Assert.Equal("remote mutation", await File.ReadAllTextAsync(Path.Combine(root, "uploaded.txt")));

            var renamed = FtpRemoteClient.GetChildUri(rootUri, "renamed.txt", false);
            await FtpRemoteClient.RenameAsync(uploaded, renamed, credential);
            Assert.True(File.Exists(Path.Combine(root, "renamed.txt")));

            var directory = FtpRemoteClient.GetChildUri(rootUri, "new-folder", true);
            await FtpRemoteClient.CreateDirectoryAsync(directory, credential);
            Assert.True(Directory.Exists(Path.Combine(root, "new-folder")));

            await FtpRemoteClient.DeleteAsync(renamed, false, credential);
            await FtpRemoteClient.DeleteAsync(directory, true, credential);
            Assert.False(File.Exists(Path.Combine(root, "renamed.txt")));
            Assert.False(Directory.Exists(Path.Combine(root, "new-folder")));
        }
        finally
        {
            Directory.Delete(root, true);
            Directory.Delete(local, true);
        }
    }
}
