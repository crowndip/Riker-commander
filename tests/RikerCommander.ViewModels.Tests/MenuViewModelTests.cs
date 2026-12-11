using System;
using System.IO;
using System.Linq;
using RikerCommander.Avalonia.Interfaces;
using RikerCommander.ViewModels.Implementations.Dialogs;
using RikerCommander.ViewModels.Implementations.MainWindow;
using RikerCommander.ViewModels.Implementations.Menu;
using RikerCommander.ViewModels.Services.Interfaces;
using Moq;
using Xunit;

namespace RikerCommander.ViewModels.Tests;

public class MenuViewModelTests
{
    [Fact]
    public void SelectionListCodecRoundTripsDistinctPaths()
    {
        var root = Path.GetFullPath(Path.Combine(Path.GetTempPath(), "rikercommander-selection"));
        var first = Path.Combine(root, "first.txt");
        var second = Path.Combine(root, "second.txt");

        var serialized = SelectionListCodec.Serialize(new[] {first, second, first});
        var parsed = SelectionListCodec.Parse(serialized, root);

        Assert.Equal(2, parsed.Count);
        Assert.Contains(parsed, path => string.Equals(path, first, StringComparison.OrdinalIgnoreCase));
        Assert.Contains(parsed, path => string.Equals(path, second, StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void SelectionListCodecResolvesRelativeAndQuotedNames()
    {
        var root = Path.GetFullPath(Path.Combine(Path.GetTempPath(), "rikercommander-selection"));
        var parsed = SelectionListCodec.Parse("alpha.txt\n\"folder/beta.txt\"\n", root);

        Assert.Contains(parsed, path => string.Equals(path, Path.Combine(root, "alpha.txt"), StringComparison.OrdinalIgnoreCase));
        Assert.Contains(parsed, path => string.Equals(path, Path.Combine(root, "folder", "beta.txt"), StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void TestAppClosing()
    {
        var applicationCloserMock = new Mock<IApplicationCloser>();
        applicationCloserMock
            .Setup(m => m.CloseApp())
            .Verifiable();
        var dialogServiceMock = new Mock<IDialogService>();
        var menuViewModel = new MenuViewModel(applicationCloserMock.Object, dialogServiceMock.Object);

        Assert.True(menuViewModel.ExitCommand.CanExecute(null));
        menuViewModel.ExitCommand.Execute(null);

        applicationCloserMock.Verify(m => m.CloseApp(), Times.Once());
    }

    [Fact]
    public void TestAboutDialogOpening()
    {
        var applicationCloserMock = new Mock<IApplicationCloser>();
        var dialogServiceMock = new Mock<IDialogService>();
        dialogServiceMock
            .Setup(m => m.ShowDialogAsync(nameof(AboutDialogViewModel)))
            .Verifiable();
        var menuViewModel = new MenuViewModel(applicationCloserMock.Object, dialogServiceMock.Object);

        Assert.True(menuViewModel.AboutCommand.CanExecute(null));
        menuViewModel.AboutCommand.Execute(null);

        dialogServiceMock.Verify(m => m.ShowDialogAsync(nameof(AboutDialogViewModel)), Times.Once());
    }

    [Fact]
    public void TestSettingsDialogOpening()
    {
        var applicationCloserMock = new Mock<IApplicationCloser>();
        var dialogServiceMock = new Mock<IDialogService>();
        dialogServiceMock
            .Setup(m => m.ShowDialogAsync(nameof(SettingsDialogViewModel)))
            .Verifiable();
        var menuViewModel = new MenuViewModel(applicationCloserMock.Object, dialogServiceMock.Object);

        Assert.True(menuViewModel.OpenSettingsCommand.CanExecute(null));
        menuViewModel.OpenSettingsCommand.Execute(null);

        dialogServiceMock.Verify(m => m.ShowDialogAsync(nameof(SettingsDialogViewModel)), Times.Once());
    }

    [Theory]
    [InlineData("server|ftp://example.org/pub/", "", "ftp://example.org/pub/")]
    [InlineData("secure|ftps://example.org/files/|filip", "filip", "ftps://example.org/files/")]
    public void FtpProfileRoundTripsWithoutPassword(string source, string userName, string expectedUri)
    {
        Assert.True(FtpConnectionProfile.TryParse(source, out var profile));
        Assert.Equal(userName, profile.UserName);
        Assert.Equal(expectedUri, profile.Uri.AbsoluteUri);
        Assert.True(FtpConnectionProfile.TryParse(profile.Serialize(), out var roundTrip));
        Assert.Equal(profile.Name, roundTrip.Name);
        Assert.Equal(profile.UserName, roundTrip.UserName);
        Assert.Equal(profile.Uri, roundTrip.Uri);
    }

    [Fact]
    public void SftpProfileRoundTripsPinnedHostKeyWithoutPassword()
    {
        const string fingerprint = "SHA256:AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA";
        var source = $"secure-shell|sftp://example.org/home/|filip|{fingerprint}";

        Assert.True(FtpConnectionProfile.TryParse(source, out var profile));
        Assert.Equal(fingerprint, profile.HostKeyFingerprint);
        Assert.Equal(source, profile.Serialize());
        Assert.DoesNotContain("password", profile.Serialize());
    }

    [Theory]
    [InlineData("AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA", true)]
    [InlineData("SHA256:AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA", true)]
    [InlineData("SHA256:not-base64", false)]
    [InlineData("MD5:00:11:22", false)]
    public void SftpHostKeyFingerprintValidationIsStrict(string fingerprint, bool expected)
    {
        Assert.Equal(expected, FtpConnectionProfile.IsValidHostKeyFingerprint(fingerprint));
    }

    [Fact]
    public void FtpProfileRejectsEmbeddedCredentials()
    {
        Assert.False(FtpConnectionProfile.TryParse("unsafe|ftp://user:password@example.org/", out _));
    }

    [Theory]
    [InlineData("ftp://example.org/file", "ftp://example.org/base/", true)]
    [InlineData("ftp://EXAMPLE.org:21/file", "ftp://example.org/base/", true)]
    [InlineData("ftps://example.org/file", "ftp://example.org/base/", false)]
    [InlineData("ftp://other.example.org/file", "ftp://example.org/base/", false)]
    [InlineData("ftp://example.org:2121/file", "ftp://example.org/base/", false)]
    public void FtpCredentialsAreRestrictedToTheConnectedAuthority(string candidate, string active, bool expected)
    {
        Assert.Equal(expected,
            FtpDownloadSecurity.IsSameAuthority(new Uri(candidate), new Uri(active)));
    }

    [Fact]
    public void FtpProfileEditorValidationRejectsUnsafeFields()
    {
        Assert.True(FtpConnectionProfile.TryCreate(
            "production", "ftps://example.org/files/", "filip", out var profile));
        Assert.Equal("production|ftps://example.org/files/|filip", profile.Serialize());
        Assert.False(FtpConnectionProfile.TryCreate(
            "unsafe|name", "ftp://example.org/", "filip", out _));
        Assert.False(FtpConnectionProfile.TryCreate(
            "unsafe", "ftp://user:secret@example.org/", "filip", out _));
    }

    [Fact]
    public void FtpDirectoryListingParserSupportsUnixAndWindowsServers()
    {
        const string listing =
            "drwxr-xr-x 2 owner group 4096 Dec 08 20:10 reports\r\n" +
            "-rw-r--r-- 1 owner group 125 Dec 07 2025 summary.txt\r\n" +
            "12-08-26  08:12PM       <DIR>          uploads\r\n" +
            "12-08-26  08:13PM                 512 readme.md\r\n";

        var entries = FtpDirectoryListingParser.Parse(listing);

        Assert.Equal(4, entries.Count);
        Assert.True(entries.Single(entry => entry.Name == "reports").IsDirectory);
        Assert.True(entries.Single(entry => entry.Name == "uploads").IsDirectory);
        Assert.Equal(125, entries.Single(entry => entry.Name == "summary.txt").Size);
        Assert.Equal(512, entries.Single(entry => entry.Name == "readme.md").Size);
    }

    [Fact]
    public void FtpRemoteChildUriEscapesAFileNameAsOnePathSegment()
    {
        var uri = FtpRemoteClient.GetChildUri(
            new Uri("ftps://example.org/reports/"), "Q4 results #1.txt", false);

        Assert.Equal("ftps://example.org/reports/Q4%20results%20%231.txt", uri.AbsoluteUri);
        Assert.Throws<InvalidDataException>(() => FtpRemoteClient.GetChildUri(
            new Uri("ftp://example.org/"), "../secret", false));
    }

    [Fact]
    public void SftpRemotePathDecodesSafeSegmentsAndRejectsEncodedSeparators()
    {
        Assert.Equal("/home/Filip J/reports",
            FtpRemoteClient.GetSftpPath(new Uri("sftp://example.org/home/Filip%20J/reports/")));
        Assert.Throws<InvalidDataException>(() =>
            FtpRemoteClient.GetSftpPath(new Uri("sftp://example.org/home/a%2Fb")));
        Assert.Throws<InvalidDataException>(() =>
            FtpRemoteClient.GetSftpPath(new Uri("sftp://example.org/home/a%00b")));
    }

    [Fact]
    public void RemotePanelProjectionAppliesLiveHiddenFilePreference()
    {
        var entries = new[]
        {
            new FtpRemoteEntry("visible.txt", false, 1, null),
            new FtpRemoteEntry(".hidden", false, 2, null),
            new FtpRemoteEntry(".config", true, null, null)
        };

        Assert.Equal(new[] {"visible.txt"},
            FtpRemotePanelProjection.Filter(entries, false).Select(entry => entry.Name));
        Assert.Equal(3, FtpRemotePanelProjection.Filter(entries, true).Count);
    }
}