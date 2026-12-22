using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Threading;
using System.Threading.Tasks;
using RikerCommander.Services.Abstractions;
using RikerCommander.Services.Abstractions.Models.Viewer;
using RikerCommander.ViewModels.Implementations.MainWindow;
using RikerCommander.ViewModels.Interfaces.MainWindow.FilePanels;
using RikerCommander.ViewModels.Interfaces.MainWindow.FilePanels.Nodes;
using RikerCommander.ViewModels.Services.Interfaces;
using Moq;
using Xunit;

namespace RikerCommander.ViewModels.Tests;

public sealed class QuickViewViewModelTests
{
    [Fact]
    public async Task QuickViewLoadsSelectedTextFile()
    {
        var file = CreateFile("notes.txt", 12);
        var panel = CreatePanel(file.Object);
        var mediator = CreateMediator(panel.Object, true);
        var viewer = new Mock<IFileViewerService>();
        viewer.Setup(service => service.ReadPageAsync(
                "notes.txt", 0, It.IsAny<int>(), FileViewerMode.Text, null,
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(new FileViewerPage
            {
                FilePath = "notes.txt",
                Content = "hello world",
                EncodingName = "utf-8",
                BytesRead = 11,
                FileLength = 11,
                IsProbablyBinary = false
            });

        using var viewModel = new QuickViewViewModel(mediator.Object, viewer.Object);
        mediator.Raise(service => service.QuickViewChanged += null, EventArgs.Empty);
        await viewModel.RefreshAsync();

        Assert.True(viewModel.IsVisible);
        Assert.True(viewModel.IsTextPreview);
        Assert.Equal("notes.txt", viewModel.FileName);
        Assert.Equal("hello world", viewModel.Content);
        Assert.Contains("text", viewModel.StatusMessage);
    }

    [Fact]
    public async Task QuickViewListsZipArchiveEntries()
    {
        var directory = Directory.CreateTempSubdirectory("riker-quick-view-");
        var path = Path.Combine(directory.FullName, "archive.zip");
        try
        {
            using (var archive = ZipFile.Open(path, ZipArchiveMode.Create))
            {
                var entry = archive.CreateEntry("folder/readme.txt");
                using var writer = new StreamWriter(entry.Open());
                writer.Write("hello");
            }

            var file = CreateFile(path, new FileInfo(path).Length);
            var panel = CreatePanel(file.Object);
            var mediator = CreateMediator(panel.Object, true);
            using var viewModel = new QuickViewViewModel(mediator.Object, new Mock<IFileViewerService>().Object);
            mediator.Raise(service => service.QuickViewChanged += null, EventArgs.Empty);
            await viewModel.RefreshAsync();

            Assert.Contains("folder/readme.txt", viewModel.Content);
            Assert.Contains("archive listing", viewModel.StatusMessage);
        }
        finally
        {
            directory.Delete(true);
        }
    }

    [Fact]
    public async Task QuickViewAutomaticallyUsesHexForBinaryFile()
    {
        var file = CreateFile("payload.bin", 4);
        var panel = CreatePanel(file.Object);
        var mediator = CreateMediator(panel.Object, true);
        var viewer = new Mock<IFileViewerService>();
        viewer.Setup(service => service.ReadPageAsync(
                "payload.bin", 0, It.IsAny<int>(), FileViewerMode.Text, null,
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(new FileViewerPage
            {
                FilePath = "payload.bin",
                Content = "binary",
                EncodingName = "utf-8",
                BytesRead = 4,
                FileLength = 4,
                IsProbablyBinary = true
            });
        viewer.Setup(service => service.ReadPageAsync(
                "payload.bin", 0, It.IsAny<int>(), FileViewerMode.Hex, null,
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(new FileViewerPage
            {
                FilePath = "payload.bin",
                Content = "00000000  00 01 02 03",
                EncodingName = "utf-8",
                BytesRead = 4,
                FileLength = 4,
                IsProbablyBinary = true
            });

        using var viewModel = new QuickViewViewModel(mediator.Object, viewer.Object);
        mediator.Raise(service => service.QuickViewChanged += null, EventArgs.Empty);
        await viewModel.RefreshAsync();

        Assert.Contains("00 01 02 03", viewModel.Content);
        Assert.Contains("hex", viewModel.StatusMessage);
        viewer.Verify(service => service.ReadPageAsync(
            "payload.bin", 0, It.IsAny<int>(), FileViewerMode.Hex, null,
            It.IsAny<CancellationToken>()), Times.AtLeastOnce);
    }

    [Fact]
    public async Task QuickViewFollowsUnmarkedCursorRatherThanUnrelatedMarks()
    {
        var marked = CreateFile("marked.txt", 5);
        var cursor = CreateFile("cursor.txt", 6);
        var panel = CreatePanel(marked.Object);
        panel.SetupGet(value => value.FocusedNode).Returns(cursor.Object);
        var mediator = CreateMediator(panel.Object, true);
        var viewer = new Mock<IFileViewerService>();
        viewer.Setup(service => service.ReadPageAsync("cursor.txt", 0, It.IsAny<int>(), FileViewerMode.Text,
                null, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new FileViewerPage {FilePath = "cursor.txt", Content = "cursor", FileLength = 6, BytesRead = 6});
        using var vm = new QuickViewViewModel(mediator.Object, viewer.Object);
        mediator.Raise(service => service.QuickViewChanged += null, EventArgs.Empty);

        await vm.RefreshAsync();

        Assert.Equal("cursor.txt", vm.FilePath);
        Assert.Equal("cursor", vm.Content);
        viewer.Verify(service => service.ReadPageAsync("marked.txt", It.IsAny<long>(), It.IsAny<int>(),
            It.IsAny<FileViewerMode>(), It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
        panel.SetupGet(value => value.FocusedNode).Returns(new Mock<IDirectoryViewModel>().Object);
        await vm.RefreshAsync();
        Assert.Empty(vm.Content);
        Assert.Equal(marked.Object, Assert.Single(panel.Object.SelectedFileSystemNodes));
    }

    [Fact]
    public void ClosingQuickViewUsesMediatorToggle()
    {
        var panel = CreatePanel();
        var mediator = CreateMediator(panel.Object, true);
        var viewer = new Mock<IFileViewerService>();
        using var viewModel = new QuickViewViewModel(mediator.Object, viewer.Object);
        mediator.Raise(service => service.QuickViewChanged += null, EventArgs.Empty);

        viewModel.CloseCommand.Execute(null);

        mediator.Verify(service => service.ToggleQuickView(), Times.Once);
    }

    private static Mock<IFileViewModel> CreateFile(string path, long size)
    {
        var file = new Mock<IFileViewModel>();
        file.SetupGet(node => node.FullPath).Returns(path);
        file.SetupGet(node => node.Size).Returns(size);
        return file;
    }

    private static Mock<IFilesPanelViewModel> CreatePanel(params IFileSystemNodeViewModel[] nodes)
    {
        var panel = new Mock<IFilesPanelViewModel>();
        panel.SetupGet(viewModel => viewModel.SelectedFileSystemNodes)
            .Returns(new List<IFileSystemNodeViewModel>(nodes));
        return panel;
    }

    private static Mock<IFilesOperationsMediator> CreateMediator(
        IFilesPanelViewModel activePanel,
        bool quickViewEnabled)
    {
        var mediator = new Mock<IFilesOperationsMediator>();
        mediator.SetupGet(service => service.ActiveFilesPanelViewModel).Returns(activePanel);
        mediator.SetupGet(service => service.IsQuickViewEnabled).Returns(quickViewEnabled);
        return mediator;
    }
}
