using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Moq;
using RikerCommander.Services.Abstractions;
using RikerCommander.ViewModels.Implementations.MainWindow.SizeTree;
using RikerCommander.ViewModels.Interfaces.MainWindow.FilePanels;
using RikerCommander.ViewModels.Services.Implementations;
using RikerCommander.ViewModels.Services.Interfaces;
using Xunit;

namespace RikerCommander.ViewModels.Tests.MainWindow;

public sealed class SizeTreeTests : IDisposable
{
    private readonly string _root;

    public SizeTreeTests()
    {
        // root/
        //   big/      a.bin 2000, sub/b.bin 2000
        //   small/    c.bin 100
        //   root.txt  500
        _root = Path.Combine(Path.GetTempPath(), "rc-size-tree-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Path.Combine(_root, "big", "sub"));
        Directory.CreateDirectory(Path.Combine(_root, "small"));
        WriteFile(Path.Combine(_root, "big", "a.bin"), 2000);
        WriteFile(Path.Combine(_root, "big", "sub", "b.bin"), 2000);
        WriteFile(Path.Combine(_root, "small", "c.bin"), 100);
        WriteFile(Path.Combine(_root, "root.txt"), 500);
    }

    public void Dispose()
    {
        try
        {
            Directory.Delete(_root, recursive: true);
        }
        catch (IOException)
        {
        }
    }

    [Fact]
    public void ScannerMeasuresSortsAndAddsFilesEntry()
    {
        var root = DirectorySizeScanner.Scan(_root, null, CancellationToken.None);

        Assert.Equal(4600, root.Size);
        Assert.Equal(4, root.FileCount);
        Assert.Equal(3, root.FolderCount);
        Assert.Equal(100, root.Percent);

        Assert.Equal(3, root.Children.Count);

        var big = root.Children[0];
        Assert.Equal(4000, big.Size);
        Assert.Equal(87.0, big.Percent);
        Assert.Same(root, big.Parent);

        var filesEntry = root.Children[1];
        Assert.True(filesEntry.IsFilesEntry);
        Assert.Equal("[1 file]", filesEntry.Name);
        Assert.Equal(500, filesEntry.Size);
        Assert.Equal(_root, Path.TrimEndingDirectorySeparator(filesEntry.FullPath));

        var small = root.Children[2];
        Assert.Equal(100, small.Size);
        Assert.Empty(small.Children);
    }

    [Fact]
    public void ScannerHonoursCancellation()
    {
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();

        Assert.ThrowsAny<OperationCanceledException>(
            () => DirectorySizeScanner.Scan(_root, null, cancellation.Token));
    }

    [Fact]
    public async Task ScanThenSelectingNodeNavigatesActivePane()
    {
        var (viewModel, panel) = CreateViewModel();

        await viewModel.ScanAsync(_root);

        Assert.NotNull(viewModel.Root);
        Assert.True(viewModel.Root.IsExpanded);
        Assert.False(viewModel.IsScanning);
        Assert.Equal("start", panel.Object.CurrentDirectory);

        var big = viewModel.Root.Children[0];
        viewModel.SelectedNode = big;

        Assert.Equal(big.FullPath, panel.Object.CurrentDirectory);
    }

    [Fact]
    public async Task FollowLargestExpandsDownToTheBiggestFolder()
    {
        var (viewModel, panel) = CreateViewModel();
        await viewModel.ScanAsync(_root);
        SizeTreeNodeViewModel revealed = null;
        viewModel.NodeRevealRequested += (_, node) => revealed = node;

        viewModel.FollowLargest();

        var big = viewModel.Root.Children[0];
        var sub = big.Children.Single(c => c.Name == "sub");
        Assert.True(big.IsExpanded);
        Assert.Same(sub, viewModel.SelectedNode);
        Assert.Same(sub, revealed);
        Assert.Equal(sub.FullPath, panel.Object.CurrentDirectory);
    }

    [Fact]
    public async Task RescanSelectedPropagatesSizeChangesToAncestors()
    {
        var (viewModel, _) = CreateViewModel();
        await viewModel.ScanAsync(_root);
        var big = viewModel.Root.Children[0];
        var sub = big.Children.Single(c => c.Name == "sub");
        viewModel.SelectedNode = sub;

        WriteFile(Path.Combine(_root, "big", "sub", "d.bin"), 1000);
        await viewModel.RescanSelectedAsync();

        Assert.Equal(3000, sub.Size);
        Assert.Equal(2, sub.FileCount);
        Assert.Equal(5000, big.Size);
        Assert.Equal(5600, viewModel.Root.Size);
        Assert.Equal(5, viewModel.Root.FileCount);
        Assert.Same(sub, big.Children[0]);
        Assert.Equal(60.0, sub.Percent);
        Assert.False(viewModel.IsScanning);
    }

    [Fact]
    public async Task RescanSelectedRemovesDeletedFolder()
    {
        var (viewModel, _) = CreateViewModel();
        await viewModel.ScanAsync(_root);
        var small = viewModel.Root.Children.Single(c => c.Name == "small");
        viewModel.SelectedNode = small;

        Directory.Delete(Path.Combine(_root, "small"), recursive: true);
        await viewModel.RescanSelectedAsync();

        Assert.DoesNotContain(small, viewModel.Root.Children);
        Assert.Same(viewModel.Root, viewModel.SelectedNode);
        Assert.Equal(4500, viewModel.Root.Size);
        Assert.Equal(3, viewModel.Root.FileCount);
        Assert.Equal(2, viewModel.Root.FolderCount);
    }

    [Fact]
    public async Task ScanOfMissingFolderReportsStatusWithoutScanning()
    {
        var (viewModel, _) = CreateViewModel();

        await viewModel.ScanAsync(Path.Combine(_root, "does-not-exist"));

        Assert.Null(viewModel.Root);
        Assert.StartsWith("Folder not found", viewModel.StatusText);
    }

    [Fact]
    public void SizeTreeAndQuickViewAreMutuallyExclusive()
    {
        var mediator = new FilesOperationsMediator(new Mock<IDirectoryService>().Object);
        var sizeTreeChanges = 0;
        mediator.SizeTreeChanged += (_, _) => sizeTreeChanges++;

        mediator.ToggleSizeTree();
        Assert.True(mediator.IsSizeTreeEnabled);

        mediator.ToggleQuickView();
        Assert.True(mediator.IsQuickViewEnabled);
        Assert.False(mediator.IsSizeTreeEnabled);

        mediator.ToggleSizeTree();
        Assert.True(mediator.IsSizeTreeEnabled);
        Assert.False(mediator.IsQuickViewEnabled);
        Assert.Equal(3, sizeTreeChanges);
    }

    [Theory]
    [InlineData(0, "0 B")]
    [InlineData(512, "512 B")]
    [InlineData(1536, "1.50 KB")]
    [InlineData(15L * 1024 * 1024, "15.0 MB")]
    [InlineData(5L * 1024 * 1024 * 1024, "5.00 GB")]
    public void FormatSizeUsesReadableUnits(long bytes, string expected) =>
        Assert.Equal(expected, SizeTreeNodeViewModel.FormatSize(bytes).Replace(',', '.'));

    private (SizeTreeViewModel ViewModel, Mock<IFilesPanelViewModel> Panel) CreateViewModel()
    {
        var panel = new Mock<IFilesPanelViewModel>();
        panel.SetupProperty(p => p.CurrentDirectory, "start");
        var mediator = new Mock<IFilesOperationsMediator>();
        mediator.SetupGet(m => m.ActiveFilesPanelViewModel).Returns(panel.Object);
        return (new SizeTreeViewModel(mediator.Object), panel);
    }

    private static void WriteFile(string path, int size) => File.WriteAllBytes(path, new byte[size]);
}
