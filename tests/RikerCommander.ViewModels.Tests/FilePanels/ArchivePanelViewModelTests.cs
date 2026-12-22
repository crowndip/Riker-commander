using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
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
        browser.SelectedEntries.Add(browser.SelectedEntry);
        browser.OpenCommand.Execute(null);
        Assert.Empty(browser.SelectedEntries);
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
        service.Setup(service => service.ListEntriesAsync("sample.zip", It.IsAny<string>(), It.IsAny<CancellationToken>()))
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
        browser.SelectedEntries.Add(browser.SelectedEntry);
        service.Setup(service => service.ListEntriesAsync("sample.zip", It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidDataException("Archive changed"));

        await browser.LoadAsync();
        Assert.Contains("Archive changed", browser.StatusMessage);
        await browser.ExtractSelectedAsync();

        Assert.Empty(browser.Entries);
        Assert.Null(browser.SelectedEntry);
        Assert.Empty(browser.SelectedEntries);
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
                .Returns((string _, string output, IReadOnlyCollection<string> keys, string _) =>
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

    [Theory]
    [InlineData("files")]
    [InlineData("folders")]
    [InlineData("mixed")]
    public async Task CopiesMultipleSelectedItemsFromNestedDirectoryInOneBatch(string selection)
    {
        var root = Directory.CreateTempSubdirectory("archive-batch-");
        try
        {
            var entries = new[]
            {
                new ArchiveEntryInfo("container/first.txt", false, 1, 1),
                new ArchiveEntryInfo("container/second.txt", false, 1, 1),
                new ArchiveEntryInfo("container/folder/nested/child.txt", false, 1, 1),
                new ArchiveEntryInfo("container/folder/empty/", true, 0, 0),
                new ArchiveEntryInfo("container/empty/", true, 0, 0),
                new ArchiveEntryInfo("container/folder-other/skip.txt", false, 1, 1)
            };
            var service = CreateService(entries);
            string[] requested = null;
            service.Setup(s => s.ExtractSelectedAsync("sample.zip", It.IsAny<string>(), It.IsAny<IReadOnlyCollection<string>>()))
                .Returns((string _, string output, IReadOnlyCollection<string> keys, string _) =>
                {
                    requested = keys.ToArray();
                    foreach (var key in keys)
                    {
                        var entry = entries.Single(e => e.Key == key);
                        var path = Path.Combine(output, key.Replace('/', Path.DirectorySeparatorChar));
                        if (entry.IsDirectory)
                        {
                            Directory.CreateDirectory(path);
                        }
                        else
                        {
                            Directory.CreateDirectory(Path.GetDirectoryName(path));
                            File.WriteAllText(path, key);
                        }
                    }
                    return Task.CompletedTask;
                });
            var prompts = 0;
            ArchivePanelViewModel browser = null;
            browser = new ArchivePanelViewModel("sample.zip", service.Object, NullLogger.Instance, () => { },
                () => root.FullName, (prompt, initial) =>
                {
                    prompts++;
                    Assert.Equal(selection == "mixed" ? "Copy 3 selected items to:" : "Copy 2 selected items to:", prompt);
                    Assert.Equal(root.FullName, initial);
                    browser.SelectedEntries.Clear();
                    return Task.FromResult(initial);
                });
            await browser.LoadAsync();
            browser.SelectedEntry = browser.Entries.Single(e => e.Name == "container");
            browser.OpenCommand.Execute(null);
            var names = selection switch
            {
                "files" => new[] {"first.txt", "second.txt"},
                "folders" => new[] {"folder", "empty"},
                _ => new[] {"first.txt", "folder", "empty"}
            };
            foreach (var name in names)
            {
                browser.SelectedEntries.Add(browser.Entries.Single(e => e.Name == name));
            }
            browser.SelectedEntries.Add(browser.SelectedEntries[0]);
            browser.SelectedEntries.Add(browser.Entries[0]);
            browser.SelectedEntry = browser.Entries.Single(e => e.Name == "folder-other");

            await browser.ExtractSelectedAsync();

            var expectedKeys = entries.Where(e => names.Any(name => e.Key == "container/" + name ||
                e.Key.StartsWith("container/" + name + "/", StringComparison.Ordinal))).Select(e => e.Key).OrderBy(k => k);
            Assert.Equal(expectedKeys, requested.OrderBy(k => k));
            service.Verify(s => s.ExtractSelectedAsync("sample.zip", It.IsAny<string>(), It.IsAny<IReadOnlyCollection<string>>()), Times.Once);
            Assert.Equal(1, prompts);
            Assert.Equal(names.OrderBy(n => n), Directory.GetFileSystemEntries(root.FullName).Select(Path.GetFileName).OrderBy(n => n));
            Assert.False(Directory.Exists(Path.Combine(root.FullName, "container")));
            Assert.False(Directory.Exists(Path.Combine(root.FullName, "folder-other")));
            if (names.Contains("first.txt"))
            {
                Assert.Equal("container/first.txt", File.ReadAllText(Path.Combine(root.FullName, "first.txt")));
            }
            if (names.Contains("folder"))
            {
                Assert.Equal("container/folder/nested/child.txt",
                    File.ReadAllText(Path.Combine(root.FullName, "folder", "nested", "child.txt")));
                Assert.True(Directory.Exists(Path.Combine(root.FullName, "folder", "empty")));
                Assert.True(Directory.Exists(Path.Combine(root.FullName, "empty")));
            }
            Assert.Equal($"Copied {names.Length} items to '{root.FullName}'.", browser.StatusMessage);
            Assert.False(browser.IsLoading);
        }
        finally
        {
            root.Delete(true);
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task AnyExistingBatchTargetCancelsBeforeExtractingAnything(bool existingDirectory)
    {
        var root = Directory.CreateTempSubdirectory("archive-conflict-");
        try
        {
            var conflict = Path.Combine(root.FullName, "second.txt");
            if (existingDirectory)
            {
                Directory.CreateDirectory(conflict);
            }
            else
            {
                File.WriteAllText(conflict, "original");
            }
            var service = CreateService(new ArchiveEntryInfo("first.txt", false, 1, 1),
                new ArchiveEntryInfo("second.txt", false, 1, 1));
            var browser = new ArchivePanelViewModel("sample.zip", service.Object, NullLogger.Instance, () => { }, () => root.FullName);
            await browser.LoadAsync();
            foreach (var entry in browser.Entries.Where(e => !e.IsParent))
            {
                browser.SelectedEntries.Add(entry);
            }

            await browser.ExtractSelectedAsync();

            Assert.Contains("already exists", browser.StatusMessage);
            Assert.Contains("Nothing was copied", browser.StatusMessage);
            Assert.Equal(conflict, Assert.Single(Directory.GetFileSystemEntries(root.FullName)));
            if (!existingDirectory)
            {
                Assert.Equal("original", File.ReadAllText(conflict));
            }
            service.Verify(s => s.ExtractSelectedAsync(It.IsAny<string>(), It.IsAny<string>(),
                It.IsAny<IReadOnlyCollection<string>>()), Times.Never);
        }
        finally
        {
            root.Delete(true);
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task FailedBatchStagingDoesNotCopyAnyItemsAndCleansUp(bool extractionThrows)
    {
        var root = Directory.CreateTempSubdirectory("archive-incomplete-");
        try
        {
            var service = CreateService(new ArchiveEntryInfo("first.txt", false, 1, 1),
                new ArchiveEntryInfo("second.txt", false, 1, 1));
            service.Setup(s => s.ExtractSelectedAsync("sample.zip", It.IsAny<string>(), It.IsAny<IReadOnlyCollection<string>>()))
                .Returns((string _, string output, IReadOnlyCollection<string> _, string _) =>
                {
                    Directory.CreateDirectory(output);
                    File.WriteAllText(Path.Combine(output, "first.txt"), "first");
                    if (extractionThrows)
                    {
                        throw new IOException("Archive could not be read.");
                    }
                    return Task.CompletedTask;
                });
            var browser = new ArchivePanelViewModel("sample.zip", service.Object, NullLogger.Instance, () => { }, () => root.FullName);
            await browser.LoadAsync();
            foreach (var entry in browser.Entries.Where(e => !e.IsParent))
            {
                browser.SelectedEntries.Add(entry);
            }

            await browser.ExtractSelectedAsync();

            Assert.StartsWith("Extraction failed:", browser.StatusMessage);
            Assert.Empty(Directory.GetFileSystemEntries(root.FullName));
            Assert.False(browser.IsLoading);
        }
        finally
        {
            root.Delete(true);
        }
    }

    [Fact]
    public async Task CancellingBatchCopyPromptExtractsNothing()
    {
        var service = CreateService(new ArchiveEntryInfo("first.txt", false, 1, 1), new ArchiveEntryInfo("second.txt", false, 1, 1));
        ArchivePanelViewModel browser = null;
        browser = new ArchivePanelViewModel("sample.zip", service.Object, NullLogger.Instance, () => { },
            () => "destination", (_, _) =>
            {
                browser.SelectedEntries.Clear();
                return Task.FromResult<string>(null);
            });
        await browser.LoadAsync();
        foreach (var entry in browser.Entries.Where(e => !e.IsParent))
        {
            browser.SelectedEntries.Add(entry);
        }

        await browser.ExtractSelectedAsync();

        Assert.Equal("Copy cancelled.", browser.StatusMessage);
        Assert.False(browser.IsLoading);
        service.Verify(s => s.ExtractSelectedAsync(It.IsAny<string>(), It.IsAny<string>(),
            It.IsAny<IReadOnlyCollection<string>>()), Times.Never);
    }

    [Fact]
    public async Task DestinationCreatedDuringExtractionIsNotOverwrittenAndPartialCopyIsReported()
    {
        var root = Directory.CreateTempSubdirectory("archive-late-conflict-");
        try
        {
            var service = CreateService(new ArchiveEntryInfo("first.txt", false, 1, 1),
                new ArchiveEntryInfo("second.txt", false, 1, 1));
            service.Setup(s => s.ExtractSelectedAsync("sample.zip", It.IsAny<string>(), It.IsAny<IReadOnlyCollection<string>>()))
                .Returns((string _, string output, IReadOnlyCollection<string> _, string _) =>
                {
                    Directory.CreateDirectory(output);
                    File.WriteAllText(Path.Combine(output, "first.txt"), "first");
                    File.WriteAllText(Path.Combine(output, "second.txt"), "second");
                    File.WriteAllText(Path.Combine(root.FullName, "second.txt"), "created by another process");
                    return Task.CompletedTask;
                });
            var browser = new ArchivePanelViewModel("sample.zip", service.Object, NullLogger.Instance, () => { }, () => root.FullName);
            await browser.LoadAsync();
            foreach (var entry in browser.Entries.Where(e => !e.IsParent))
            {
                browser.SelectedEntries.Add(entry);
            }

            await browser.ExtractSelectedAsync();

            Assert.StartsWith("Extraction failed after copying 1 of 2 items:", browser.StatusMessage);
            Assert.Equal("first", File.ReadAllText(Path.Combine(root.FullName, "first.txt")));
            Assert.Equal("created by another process", File.ReadAllText(Path.Combine(root.FullName, "second.txt")));
            Assert.Equal(2, Directory.GetFileSystemEntries(root.FullName).Length);
            Assert.False(browser.IsLoading);
        }
        finally
        {
            root.Delete(true);
        }
    }

    [Fact]
    public async Task ParentOnlySelectionDoesNotExtractAnything()
    {
        var service = CreateService(new ArchiveEntryInfo("first.txt", false, 1, 1));
        var browser = CreateBrowser(service.Object);
        await browser.LoadAsync();
        browser.SelectedEntry = browser.Entries[0];
        browser.SelectedEntries.Add(browser.Entries[0]);

        await browser.ExtractSelectedAsync();

        Assert.Contains("Select a file or folder", browser.StatusMessage);
        service.Verify(s => s.ExtractSelectedAsync(It.IsAny<string>(), It.IsAny<string>(),
            It.IsAny<IReadOnlyCollection<string>>()), Times.Never);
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
            .Returns((string _, string output, IReadOnlyCollection<string> _, string _) =>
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
        service.Setup(service => service.ListEntriesAsync("sample.zip", It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .Returns(async (string _, string _, CancellationToken token) =>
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

    [Fact]
    public async Task LoadAsync_WhenPasswordRequired_PromptsAndRetriesWithTheSuppliedPassword()
    {
        var service = new Mock<IArchiveService>();
        service.SetupSequence(s => s.ListEntriesAsync("sample.zip", null, It.IsAny<CancellationToken>()))
            .ThrowsAsync(new CryptographicException("No password supplied for encrypted zip."));
        service.Setup(s => s.ListEntriesAsync("sample.zip", "secret", It.IsAny<CancellationToken>()))
            .ReturnsAsync(new[] {new ArchiveEntryInfo("file.txt", false, 1, 1)});
        string promptedMessage = null;
        var browser = new ArchivePanelViewModel("sample.zip", service.Object, NullLogger.Instance, () => { },
            () => "destination", null, null, prompt =>
            {
                promptedMessage = prompt;
                return Task.FromResult("secret");
            });

        await browser.LoadAsync();

        Assert.Contains("sample.zip", promptedMessage);
        Assert.Equal(new[] {"[..]", "file.txt"}, browser.Entries.Select(entry => entry.Name));
        Assert.False(browser.IsLoading);
    }

    [Fact]
    public async Task LoadAsync_WhenPasswordRequired_AndPromptCancelled_ShowsTheOriginalError()
    {
        var service = new Mock<IArchiveService>();
        service.Setup(s => s.ListEntriesAsync("sample.zip", null, It.IsAny<CancellationToken>()))
            .ThrowsAsync(new CryptographicException("No password supplied for encrypted zip."));
        var browser = new ArchivePanelViewModel("sample.zip", service.Object, NullLogger.Instance, () => { },
            () => "destination", null, null, _ => Task.FromResult<string>(null));

        await browser.LoadAsync();

        Assert.Contains("No password supplied", browser.StatusMessage);
        Assert.False(browser.IsLoading);
    }

    private static Mock<IArchiveService> CreateService(params ArchiveEntryInfo[] entries)
    {
        var service = new Mock<IArchiveService>();
        service.Setup(service => service.ListEntriesAsync("sample.zip", It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(entries);
        return service;
    }

    private static ArchivePanelViewModel CreateBrowser(IArchiveService service, Action close = null) =>
        new("sample.zip", service, NullLogger.Instance, close ?? (() => { }), () => "destination");
}
