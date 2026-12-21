using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reactive;
using System.Reactive.Linq;
using System.Threading.Tasks;
using Moq;
using ReactiveUI.Reactive;
using RikerCommander.Avalonia.Interfaces;
using RikerCommander.Services.Abstractions;
using RikerCommander.ViewModels.Implementations.Dialogs;
using RikerCommander.ViewModels.Implementations.Dialogs.Results;
using RikerCommander.ViewModels.Implementations.Menu;
using RikerCommander.ViewModels.Interfaces.MainWindow.FilePanels;
using RikerCommander.ViewModels.Interfaces.MainWindow.FilePanels.Nodes;
using RikerCommander.ViewModels.Services.Interfaces;
using Xunit;

namespace RikerCommander.ViewModels.Tests;

public class DirectoryComparisonTests
{
    [Theory]
    [InlineData(true, false)]
    [InlineData(false, false)]
    [InlineData(true, true)]
    [InlineData(false, true)]
    public async Task CompareMarksMissingAndDifferentFilesInBothPanes(bool compareSizes, bool caseSensitive)
    {
        var source = new[]
        {
            File("left", "equal.txt", 100),
            File("left", "different.txt", 1024),
            File("left", "source-only.txt", 0),
            File("left", "case.txt", 5),
            File("left", "large.bin", 9007199254740992)
        };
        var target = new[]
        {
            File("right", "equal.txt", 100),
            File("right", "different.txt", 1025),
            File("right", "target-only.txt", 0),
            File("right", "CASE.txt", 5),
            File("right", "large.bin", 9007199254740993)
        };
        var sourcePanel = Panel(source);
        var targetPanel = Panel(target);
        var menu = CreateMenu(sourcePanel, targetPanel,
            new CompareDirectoriesDialogResult(compareSizes, caseSensitive, compareFileTimes: false));

        await ExecuteAsync(menu);

        var sourceExpected = new List<string> {source[2].FullPath};
        var targetExpected = new List<string> {target[2].FullPath};
        if (compareSizes)
        {
            sourceExpected.Add(source[1].FullPath);
            sourceExpected.Add(source[4].FullPath);
            targetExpected.Add(target[1].FullPath);
            targetExpected.Add(target[4].FullPath);
        }
        if (caseSensitive)
        {
            sourceExpected.Add(source[3].FullPath);
            targetExpected.Add(target[3].FullPath);
        }
        VerifySelection(sourcePanel, sourceExpected);
        VerifySelection(targetPanel, targetExpected);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task EmptyPaneMarksEveryFileInTheOtherPane(bool emptySource)
    {
        var files = new[] {File("files", "empty.txt", 0), File("files", "data.bin", 100)};
        var populated = Panel(files);
        var empty = Panel(Array.Empty<IFileSystemNodeViewModel>());
        var menu = CreateMenu(emptySource ? empty : populated, emptySource ? populated : empty,
            new CompareDirectoriesDialogResult(true, false, compareFileTimes: false));

        await ExecuteAsync(menu);

        VerifySelection(empty, Array.Empty<string>());
        VerifySelection(populated, files.Select(file => file.FullPath));
    }

    [Fact]
    public async Task IdenticalFilesIgnoreDatesAndClearPreviousMarks()
    {
        var source = File("left", "same.txt", 0);
        var target = File("right", "same.txt", 0);
        var sourcePanel = Panel(new[] {source});
        var targetPanel = Panel(new[] {target});
        sourcePanel.SetupGet(panel => panel.SelectedFileSystemNodes)
            .Returns(new List<IFileSystemNodeViewModel> {source});
        targetPanel.SetupGet(panel => panel.SelectedFileSystemNodes)
            .Returns(new List<IFileSystemNodeViewModel> {target});
        var menu = CreateMenu(sourcePanel, targetPanel, new CompareDirectoriesDialogResult(true, false, compareFileTimes: false));

        await ExecuteAsync(menu);

        VerifySelection(sourcePanel, Array.Empty<string>());
        VerifySelection(targetPanel, Array.Empty<string>());
    }

    [Fact]
    public async Task FoldersAndParentNavigationAreExcludedButFileFolderCollisionsAreMarked()
    {
        var file = File("left", "collision", 10);
        var directory = new Mock<IDirectoryViewModel>();
        directory.SetupGet(node => node.FullName).Returns("collision");
        var parent = new Mock<IDirectoryViewModel>();
        parent.SetupGet(node => node.IsParentDirectory).Returns(true);
        var source = Panel(new IFileSystemNodeViewModel[] {file, parent.Object});
        var target = Panel(new IFileSystemNodeViewModel[] {directory.Object, parent.Object});
        var menu = CreateMenu(source, target, new CompareDirectoriesDialogResult(true, false, compareFileTimes: false));

        await ExecuteAsync(menu);

        VerifySelection(source, new[] {file.FullPath});
        VerifySelection(target, Array.Empty<string>());
    }

    [Fact]
    public async Task CancelDoesNotChangeEitherSelection()
    {
        var source = Panel(new[] {File("left", "first.txt", 1)});
        var target = Panel(new[] {File("right", "second.txt", 2)});
        var menu = CreateMenu(source, target, null);

        await ExecuteAsync(menu);

        source.Verify(panel => panel.SetSelectedPaths(It.IsAny<IEnumerable<string>>()), Times.Never);
        target.Verify(panel => panel.SetSelectedPaths(It.IsAny<IEnumerable<string>>()), Times.Never);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task CompareCanMarkFilesWithDifferentModificationTimes(bool compareTimes)
    {
        var sourceFile = File("left", "same.txt", 100);
        var targetFile = File("right", "same.txt", 100);
        var sourcePanel = Panel(new[] {sourceFile});
        var targetPanel = Panel(new[] {targetFile});
        var menu = CreateMenu(sourcePanel, targetPanel,
            new CompareDirectoriesDialogResult(true, false, compareTimes));

        await ExecuteAsync(menu);

        var expected = compareTimes ? new[] {sourceFile.FullPath} : Array.Empty<string>();
        VerifySelection(sourcePanel, expected);
        VerifySelection(targetPanel, compareTimes ? new[] {targetFile.FullPath} : Array.Empty<string>());
    }

    [Theory]
    [InlineData(2, true)]
    [InlineData(5, false)]
    public async Task CompareUsesConfiguredTimestampTolerance(double toleranceSeconds, bool expectedDifferent)
    {
        var baseline = DateTime.UnixEpoch;
        var sourceFile = FileAt("left\\same.txt", "same.txt", 10, baseline);
        var targetFile = FileAt("right\\same.txt", "same.txt", 10, baseline.AddSeconds(3));
        var sourcePanel = Panel(new[] {sourceFile});
        var targetPanel = Panel(new[] {targetFile});
        var menu = CreateMenu(sourcePanel, targetPanel,
            new CompareDirectoriesDialogResult(true, false, compareFileTimes: true,
                timestampToleranceSeconds: toleranceSeconds));

        await ExecuteAsync(menu);

        VerifySelection(sourcePanel, expectedDifferent ? new[] {sourceFile.FullPath} : Array.Empty<string>());
        VerifySelection(targetPanel, expectedDifferent ? new[] {targetFile.FullPath} : Array.Empty<string>());
    }

    [Fact]
    public void DialogDefaultsToExactSizesAndReturnsChosenOptions()
    {
        var dialog = new CompareDirectoriesDialogViewModel();
        Assert.True(dialog.CompareFileSizes);
        Assert.True(dialog.CompareFileTimes);
        Assert.Equal(2, dialog.TimestampToleranceSeconds);
        Assert.False(dialog.CaseSensitiveNames);
        CompareDirectoriesDialogResult result = null;
        dialog.CloseRequested += (_, args) => result = args.Result;
        Assert.False(dialog.CompareFileContents);
        dialog.CompareFileSizes = false;
        dialog.CompareFileTimes = false;
        dialog.CompareFileContents = true;
        dialog.CaseSensitiveNames = true;
        dialog.TimestampToleranceSeconds = 5;

        dialog.CompareCommand.Execute(null);

        Assert.NotNull(result);
        Assert.False(result.CompareFileSizes);
        Assert.False(result.CompareFileTimes);
        Assert.True(result.CompareFileContents);
        Assert.True(result.CaseSensitiveNames);
        Assert.Equal(5, result.TimestampToleranceSeconds);
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    public void CompareOptionsRejectInvalidTimestampTolerance(double toleranceSeconds)
    {
        Assert.Throws<System.ArgumentOutOfRangeException>(() =>
            new CompareDirectoriesDialogResult(true, false, timestampToleranceSeconds: toleranceSeconds));
    }

    [Theory]
    [InlineData("left", "rite", true)]
    [InlineData("same", "same", false)]
    public async Task CompareChecksFileContentsWhenMetadataMatches(
        string leftContents, string rightContents, bool expectedDifferent)
    {
        var root = Path.Combine(Path.GetTempPath(), "RikerCommander-compare-" + Guid.NewGuid().ToString("N"));
        var leftDirectory = Path.Combine(root, "left");
        var rightDirectory = Path.Combine(root, "right");
        Directory.CreateDirectory(leftDirectory);
        Directory.CreateDirectory(rightDirectory);
        var leftPath = Path.Combine(leftDirectory, "same.txt");
        var rightPath = Path.Combine(rightDirectory, "same.txt");
        System.IO.File.WriteAllText(leftPath, leftContents);
        System.IO.File.WriteAllText(rightPath, rightContents);

        try
        {
            var modified = DateTime.UnixEpoch;
            var leftFile = FileAt(leftPath, "same.txt", 4, modified);
            var rightFile = FileAt(rightPath, "same.txt", 4, modified);
            var sourcePanel = Panel(new[] {leftFile});
            var targetPanel = Panel(new[] {rightFile});
            var menu = CreateMenu(sourcePanel, targetPanel,
                new CompareDirectoriesDialogResult(true, false, compareFileTimes: true, compareFileContents: true));

            await ExecuteAsync(menu);

            VerifySelection(sourcePanel, expectedDifferent ? new[] {leftPath} : Array.Empty<string>());
            VerifySelection(targetPanel, expectedDifferent ? new[] {rightPath} : Array.Empty<string>());
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    private static IFileViewModel FileAt(string path, string name, long size, DateTime modified)
    {
        var file = new Mock<IFileViewModel>();
        file.SetupGet(node => node.FullPath).Returns(path);
        file.SetupGet(node => node.FullName).Returns(name);
        file.SetupGet(node => node.Size).Returns(size);
        file.SetupGet(node => node.LastModifiedDateTime).Returns(modified);
        return file.Object;
    }

    private static IFileViewModel File(string directory, string name, long size)
    {
        var file = new Mock<IFileViewModel>();
        file.SetupGet(node => node.FullPath).Returns(directory + "\\" + name);
        file.SetupGet(node => node.FullName).Returns(name);
        file.SetupGet(node => node.Size).Returns(size);
        file.SetupGet(node => node.LastModifiedDateTime)
            .Returns(directory == "left" ? DateTime.UnixEpoch : DateTime.UnixEpoch.AddDays(1));
        return file.Object;
    }

    private static Mock<IFilesPanelViewModel> Panel(IEnumerable<IFileSystemNodeViewModel> nodes)
    {
        var panel = new Mock<IFilesPanelViewModel>();
        panel.SetupGet(value => value.FileSystemNodes).Returns(nodes);
        return panel;
    }

    private static MenuViewModel CreateMenu(Mock<IFilesPanelViewModel> source,
        Mock<IFilesPanelViewModel> target, CompareDirectoriesDialogResult result)
    {
        var mediator = new Mock<IFilesOperationsMediator>();
        mediator.SetupGet(value => value.ActiveFilesPanelViewModel).Returns(source.Object);
        mediator.SetupGet(value => value.InactiveFilesPanelViewModel).Returns(target.Object);
        var dialogs = new Mock<IDialogService>(MockBehavior.Strict);
        dialogs.Setup(value => value.ShowDialogAsync<CompareDirectoriesDialogResult>(
                nameof(CompareDirectoriesDialogViewModel)))
            .ReturnsAsync(result);
        return new MenuViewModel(Mock.Of<IApplicationCloser>(), dialogs.Object, mediator.Object,
            null, null, null, new Mock<IResourceOpeningService>(MockBehavior.Strict).Object,
            null, null, null);
    }

    private static async Task ExecuteAsync(MenuViewModel menu)
    {
        var command = Assert.IsType<ReactiveCommand<string, Unit>>(menu.MenuCommand);
        await command.Execute(MenuCommandIds.CompareDirectories);
    }

    private static void VerifySelection(Mock<IFilesPanelViewModel> panel, IEnumerable<string> expected)
    {
        var paths = expected.OrderBy(path => path, StringComparer.Ordinal).ToArray();
        panel.Verify(value => value.SetSelectedPaths(It.Is<IEnumerable<string>>(actual =>
            actual.OrderBy(path => path, StringComparer.Ordinal).SequenceEqual(paths))), Times.Once);
    }
}
