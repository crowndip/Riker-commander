using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using RikerCommander.ViewModels.Implementations.Menu;
using Xunit;

namespace RikerCommander.ViewModels.Tests.Implementations.Menu;

public sealed class PortConnectionSupportTests
{
    [Fact]
    public void AccessCodesAndUrisAreStrictlyValidated()
    {
        var code = PortConnectionProtocol.GenerateAccessCode();

        Assert.True(PortConnectionProtocol.IsValidAccessCode(code));
        Assert.False(PortConnectionProtocol.IsValidAccessCode("short"));
        Assert.Equal($"{PortConnectionProtocol.Scheme}://example.test:54837/",
            PortConnectionProtocol.CreateUri("example.test", 54837).AbsoluteUri);
        Assert.Throws<InvalidDataException>(() =>
            PortConnectionProtocol.ValidateUri(new Uri("riker-port://user:secret@example.test:54837/")));
    }

    [Fact]
    public async Task ServerAndClientSupportSandboxedFileOperations()
    {
        var root = Path.Combine(Path.GetTempPath(), "riker-port-" + Guid.NewGuid().ToString("N"));
        var clientDirectory = Path.Combine(Path.GetTempPath(), "riker-port-client-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        Directory.CreateDirectory(clientDirectory);
        try
        {
            await File.WriteAllTextAsync(Path.Combine(root, "server.txt"), "from server");
            var code = PortConnectionProtocol.GenerateAccessCode();
            await using var server = new PortConnectionServer(root, 0, code);
            await server.StartAsync();
            var rootUri = PortConnectionProtocol.CreateUri("127.0.0.1", server.Port);

            var listing = await PortRemoteClient.ListDirectoryAsync(rootUri, code);
            Assert.Contains(listing, entry => entry.Name == "server.txt" && !entry.IsDirectory);

            var downloaded = Path.Combine(clientDirectory, "downloaded.txt");
            await PortRemoteClient.DownloadFileAsync(
                FtpRemoteClient.GetChildUri(rootUri, "server.txt", false), downloaded, code);
            Assert.Equal("from server", await File.ReadAllTextAsync(downloaded));

            var uploadSource = Path.Combine(clientDirectory, "upload-source.txt");
            await File.WriteAllTextAsync(uploadSource, "from client");
            var uploadedUri = FtpRemoteClient.GetChildUri(rootUri, "uploaded.txt", false);
            await PortRemoteClient.UploadFileAsync(uploadedUri, uploadSource, code);
            Assert.Equal("from client", await File.ReadAllTextAsync(Path.Combine(root, "uploaded.txt")));

            var renamedUri = FtpRemoteClient.GetChildUri(rootUri, "renamed.txt", false);
            await PortRemoteClient.RenameAsync(uploadedUri, renamedUri, code);
            Assert.True(File.Exists(Path.Combine(root, "renamed.txt")));

            var directoryUri = FtpRemoteClient.GetChildUri(rootUri, "new-folder", true);
            await PortRemoteClient.CreateDirectoryAsync(directoryUri, code);
            Assert.True(Directory.Exists(Path.Combine(root, "new-folder")));

            await PortRemoteClient.DeleteAsync(renamedUri, code);
            await PortRemoteClient.DeleteAsync(directoryUri, code);
            Assert.False(File.Exists(Path.Combine(root, "renamed.txt")));
            Assert.False(Directory.Exists(Path.Combine(root, "new-folder")));
        }
        finally
        {
            Directory.Delete(root, true);
            Directory.Delete(clientDirectory, true);
        }
    }

    [Fact]
    public async Task ServerRejectsWrongAccessCodeAndPathTraversal()
    {
        var root = Path.Combine(Path.GetTempPath(), "riker-port-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        try
        {
            var code = PortConnectionProtocol.GenerateAccessCode();
            await using var server = new PortConnectionServer(root, 0, code);
            await server.StartAsync();
            var rootUri = PortConnectionProtocol.CreateUri("127.0.0.1", server.Port);

            await Assert.ThrowsAsync<IOException>(() =>
                PortRemoteClient.ListDirectoryAsync(rootUri, PortConnectionProtocol.GenerateAccessCode()));
            Assert.Throws<InvalidDataException>(() => server.ResolvePath("/%2E%2E/secret"));
            Assert.Throws<InvalidDataException>(() => server.ResolvePath("/safe%2Fescape"));
        }
        finally
        {
            Directory.Delete(root, true);
        }
    }
}
