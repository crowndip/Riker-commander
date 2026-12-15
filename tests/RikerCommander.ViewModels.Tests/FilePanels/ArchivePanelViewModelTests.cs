using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using RikerCommander.Services.Abstractions.Archive;
using RikerCommander.Services.Abstractions.Models.Archive;
using RikerCommander.ViewModels.Implementations.MainWindow;
using Xunit;

namespace RikerCommander.ViewModels.Tests.FilePanels;

public class ArchivePanelViewModelTests
{
    [Fact]
    public void ActionsExposeArchiveCommandsAndShortcutLabels()
    {
        var browser = CreateBrowser(CreateService().Object);

        Assert.Equal(new[] {"View [F3]", "Refresh", "Extract selected [F5]"},
            browser.Actions.Select(action => action.DisplayLabel));
        Assert.Same(browser.ViewCommand, browser.Actions[0].Command);
        Assert.Same(browser.RefreshCommand, browser.Actions[1].Command);
        Assert.Same(browser.ExtractCommand, browser.Actions[2].Command);
    }

    [Fact]
    public async Task ProjectsImmediateChildrenAndPreservesEmptyAndImplicitDirectories()
    {
        var service = CreateService(
            new ArchiveEntryInfo("z.txt", false, 9, 2),
            new ArchiveEntryInfo("implicit/nested/file.txt", false, 12, 3),
            new ArchiveEntryInfo("empty/", true, 0, 0),
            new ArchiveEntryInfo("implicit\\other.txt", false, 7, 4));
        var closed = false;
        var browser = CreateBrowser(service.Object, () => closed = true);

        await browser.LoadAsync();
        Assert.False(browser.IsLoading);
        Assert.Equal(new[] {"[..]", "empty", "implicit", "z.txt"}, browser.Entries.Select(entry => entry.Name));
        Assert.Equal(new[] {true, true, true, false}, browser.Entries.Select(entry => entry.IsDirectory));
        browser.SelectedEntry = browser.Entries.Single(entry => entry.Name == "implicit");
        browser.OpenCommand.Execute(null);
        Assert.Equal(new[] {"[..]", "nested", "other.txt"}, browser.Entries.Select(entry => entry.Name));
        Assert.Equal(7, browser.Entries[2].Size);
        browser.SelectedEntry = browser.Entries[1];
        browser.OpenCommand.Execute(null);
        Assert.Equal(new[] {"[..]", "file.txt"}, browser.Entries.Select(entry => entry.Name));
        browser.ParentCommand.Execute(null);
        Assert.Equal(new[] {"[..]", "nested", "other.txt"}, browser.Entries.Select(entry => entry.Name));
        browser.ParentCommand.Execute(null);
        browser.SelectedEntry = browser.Entries.Single(entry => entry.Name == "empty");
        browser.OpenCommand.Execute(null);
        Assert.True(Assert.Single(browser.Entries).IsParent);
        Assert.False(closed);
        browser.ParentCommand.Execute(null);
        browser.ParentCommand.Execute(null);
        Assert.True(closed);
        service.Verify(service => service.ExtractSelectedAsync(It.IsAny<string>(), It.IsAny<string>(),
            It.IsAny<IReadOnlyCollection<string>>()), Times.Never);
    }

    [Theory]
    [InlineData("../outside.txt")]
    [InlineData("/absolute.txt")]
    [InlineData("folder/../../outside.txt")]
    [InlineData("C:\\outside.txt")]
    public async Task InvalidEntryPathsReportErrorWithoutExposingPartialListing(string key)
    {
        var service = CreateService(new ArchiveEntryInfo("valid.txt", false, 1, 1),
            new ArchiveEntryInfo(key, false, 1, 1));
        var browser = CreateBrowser(service.Object);
        await browser.LoadAsync();
        Assert.Empty(browser.Entries);
        Assert.False(browser.IsLoading);
        Assert.StartsWith("Unable to open archive:", browser.StatusMessage);
        Assert.Contains("invalid entry path", browser.StatusMessage);
    }

    [Theory]
    [InlineData("folder", "folder/child.txt")]
    [InlineData("folder/child.txt", "folder")]
    public async Task ConflictingFileAndDirectoryPathsAreRejectedBeforeBrowsing(string first, string second)
    {
        var browser = CreateBrowser(CreateService(
            new ArchiveEntryInfo(first, false, 1, 1),
            new ArchiveEntryInfo(second, false, 1, 1)).Object);

        await browser.LoadAsync();

        Assert.Empty(browser.Entries);
        Assert.False(browser.IsLoading);
        Assert.Contains("conflicting entries for 'folder'", browser.StatusMessage);
    }

    [Fact]
    public async Task ReadErrorsAreShownAndEmptyArchivesStillAllowReturningToParent()
    {
        var service = new Mock<IArchiveService>();
        service.Setup(service => service.ListEntriesAsync("sample.zip", It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidDataException("Damaged archive"));
        var closed = false;
        var browser = CreateBrowser(service.Object, () => closed = true);
        await browser.LoadAsync();
        Assert.Contains("Damaged archive", browser.StatusMessage);
        Assert.False(browser.IsLoading);
        browser.ParentCommand.Execute(null);
        Assert.True(closed);

        var empty = CreateBrowser(CreateService().Object);
        await empty.LoadAsync();
        Assert.True(Assert.Single(empty.Entries).IsParent);
        Assert.Equal("0 items - read-only archive", empty.StatusMessage);
    }

    [Fact]
    public async Task FailedRefreshRemovesStaleEntriesAndSelection()
    {
        var service = CreateService(new ArchiveEntryInfo("file.txt", false, 1, 1));
        var browser = CreateBrowser(service.Object);
        await browser.LoadAsync();
        browser.SelectedEntry = browser.Entries.Single(entry => entry.Name == "file.txt");
        service.Setup(service => service.ListEntriesAsync("sample.zip", It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidDataException("Archive changed"));

        await browser.LoadAsync();
        Assert.Contains("Archive changed", browser.StatusMessage);
        await browser.ExtractSelectedAsync();

        Assert.Empty(browser.Entries);
        Assert.Null(browser.SelectedEntry);
        Assert.False(browser.IsLoading);
        Assert.Contains("Select a file or folder", browser.StatusMessage);
        service.Verify(service => service.ExtractSelectedAsync(It.IsAny<string>(), It.IsAny<string>(),
            It.IsAny<IReadOnlyCollection<string>>()), Times.Never);
    }

    [Fact]
    public async Task CopiesOnlySelectedSubtreeDirectlyIntoChosenDirectory()
    {
        var root = Path.Combine(Path.GetTempPath(), "archive-copy-" + Guid.NewGuid().ToString("N"));
        try
        {
            var service = CreateService(new ArchiveEntryInfo("folder\\file.txt", false, 10, 5),
                new ArchiveEntryInfo("folder/nested/item.txt", false, 5, 3),
                new ArchiveEntryInfo("folder-other/file.txt", false, 2, 1));
            IReadOnlyCollection<string> requested = null;
            service.Setup(service => service.ExtractSelectedAsync("sample.zip", It.IsAny<string>(),
                    It.IsAny<IReadOnlyCollection<string>>()))
                .Returns((string _, string output, IReadOnlyCollection<string> keys) =>
                {
                    requested = keys;
                    Directory.CreateDirectory(Path.Combine(output, "folder", "nested"));
                    File.WriteAllText(Path.Combine(output, "folder", "file.txt"), "a");
                    File.WriteAllText(Path.Combine(output, "folder", "nested", "item.txt"), "b");
                    return Task.CompletedTask;
                });
            var browser = new ArchivePanelViewModel("sample.zip", service.Object, NullLogger.Instance, () => { },
                () => root, (_, initial) => Task.FromResult(initial));
            await browser.LoadAsync();
            browser.SelectedEntry = browser.Entries.Single(entry => entry.Name == "folder");
            await browser.ExtractSelectedAsync();
            Assert.Equal(new[] {"folder\\file.txt", "folder/nested/item.txt"}, requested);
            Assert.Equal("b", File.ReadAllText(Path.Combine(root, "folder", "nested", "item.txt")));
            Assert.Single(Directory.GetFileSystemEntries(root));
            Assert.False(browser.IsLoading);

            await browser.ExtractSelectedAsync();
            Assert.Contains("already exists", browser.StatusMessage);
            Assert.Equal("a", File.ReadAllText(Path.Combine(root, "folder", "file.txt")));
        }
        finally
        {
            if (Directory.Exists(root))
            {
                Directory.Delete(root, true);
            }
        }
    }

    [Fact]
    public async Task CancellingTheCopyPromptExtractsNothing()
    {
        var service = CreateService(new ArchiveEntryInfo("file.txt", false, 1, 1));
        var browser = new ArchivePanelViewModel("sample.zip", service.Object, NullLogger.Instance, () => { },
            () => "destination", (_, _) => Task.FromResult<string>(null));
        await browser.LoadAsync();
        browser.SelectedEntry = browser.Entries.Single(entry => entry.Name == "file.txt");
        await browser.ExtractSelectedAsync();
        service.Verify(service => service.ExtractSelectedAsync(It.IsAny<string>(), It.IsAny<string>(),
            It.IsAny<IReadOnlyCollection<string>>()), Times.Never);
    }

    [Fact]
    public async Task ViewExtractsOneEntryToATemporaryFileAndCleansUp()
    {
        var service = CreateService(new ArchiveEntryInfo("dir/file.txt", false, 4, 4));
        service.Setup(service => service.ExtractSelectedAsync("sample.zip", It.IsAny<string>(),
                It.IsAny<IReadOnlyCollection<string>>()))
            .Returns((string _, string output, IReadOnlyCollection<string> _) =>
            {
                Directory.CreateDirectory(Path.Combine(output, "dir"));
                File.WriteAllText(Path.Combine(output, "dir", "file.txt"), "data");
                return Task.CompletedTask;
            });
        string viewed = null;
        string content = null;
        var browser = new ArchivePanelViewModel("sample.zip", service.Object, NullLogger.Instance, () => { },
            () => "destination", null, path =>
            {
                viewed = path;
                content = File.ReadAllText(path);
                return Task.CompletedTask;
            });
        await browser.LoadAsync();
        browser.SelectedEntry = browser.Entries.Single(entry => entry.Name == "dir");
        browser.OpenCommand.Execute(null);
        browser.SelectedEntry = browser.Entries.Single(entry => entry.Name == "file.txt");
        await browser.ViewSelectedAsync();
        Assert.Equal("data", content);
        Assert.False(File.Exists(viewed));
        Assert.False(browser.IsLoading);
    }

    [Fact]
    public async Task ViewRejectsFoldersAndOversizedEntries()
    {
        var service = CreateService(new ArchiveEntryInfo("big.bin", false, 40L * 1024 * 1024, 1),
            new ArchiveEntryInfo("folder/a.txt", false, 1, 1));
        var viewed = false;
        var browser = new ArchivePanelViewModel("sample.zip", service.Object, NullLogger.Instance, () => { },
            () => "destination", null, _ =>
            {
                viewed = true;
                return Task.CompletedTask;
            });
        await browser.LoadAsync();
        browser.SelectedEntry = browser.Entries.Single(entry => entry.Name == "big.bin");
        await browser.ViewSelectedAsync();
        Assert.Contains("view limit", browser.StatusMessage);
        browser.SelectedEntry = browser.Entries.Single(entry => entry.Name == "folder");
        await browser.ViewSelectedAsync();
        Assert.False(viewed);
    }

    [Fact]
    public async Task ClosingWhileReadingCancelsAndDoesNotPopulateTheClosedBrowser()
    {
        var started = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var cancelled = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var service = new Mock<IArchiveService>();
        service.Setup(service => service.ListEntriesAsync("sample.zip", It.IsAny<CancellationToken>()))
            .Returns(async (string _, CancellationToken token) =>
            {
                started.SetResult(true);
                try
                {
                    await Task.Delay(Timeout.Infinite, token);
                }
                catch (OperationCanceledException)
                {
                    cancelled.SetResult(true);
                    throw;
                }
                return Array.Empty<ArchiveEntryInfo>();
            });
        var browser = CreateBrowser(service.Object);
        var load = browser.LoadAsync();
        await started.Task.WaitAsync(TimeSpan.FromSeconds(5));
        browser.Cancel();
        await load.WaitAsync(TimeSpan.FromSeconds(5));
        Assert.True(await cancelled.Task);
        Assert.Empty(browser.Entries);
        Assert.False(browser.IsLoading);
    }

    private static Mock<IArchiveService> CreateService(params ArchiveEntryInfo[] entries)
    {
        var service = new Mock<IArchiveService>();
        service.Setup(service => service.ListEntriesAsync("sample.zip", It.IsAny<CancellationToken>()))
            .ReturnsAsync(entries);
        return service;
    }

    private static ArchivePanelViewModel CreateBrowser(IArchiveService service, Action close = null) =>
        new("sample.zip", service, NullLogger.Instance, close ?? (() => { }), () => "destination");
}
