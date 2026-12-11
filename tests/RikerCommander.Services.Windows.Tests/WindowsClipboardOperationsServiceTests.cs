using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using RikerCommander.Avalonia.Interfaces;
using RikerCommander.Services.Abstractions.Operations;
using Moq;
using Moq.AutoMock;
using Xunit;

namespace RikerCommander.Services.Windows.Tests;

public class WindowsClipboardOperationsServiceTests : System.IDisposable
{
    private readonly string _root =
        System.IO.Path.Combine(System.IO.Path.GetTempPath(), "RikerWinClip_" + System.Guid.NewGuid().ToString("N"));

    private readonly string Directory;
    private readonly string File;

    private readonly AutoMocker _autoMocker;

    public WindowsClipboardOperationsServiceTests()
    {
        _autoMocker = new AutoMocker();
        Directory = System.IO.Path.Combine(_root, "dest");
        System.IO.Directory.CreateDirectory(Directory);
        System.IO.Directory.CreateDirectory(System.IO.Path.Combine(_root, "src"));
        File = System.IO.Path.Combine(_root, "src", "File");
        System.IO.File.WriteAllText(File, "a");
    }

    public void Dispose() => System.IO.Directory.Delete(_root, true);

    [Fact]
    public async Task TestCopy()
    {
        _autoMocker
            .Setup<IClipboardService>(m => m.SetFilesAsync(It.Is<IReadOnlyList<string>>(
                l => l.Count == 2 && l.Contains(Directory) && l.Contains(File))))
            .Verifiable();

        var clipboardOperationsService = _autoMocker.CreateInstance<WindowsClipboardOperationsService>();

        await clipboardOperationsService.CopyFilesAsync(new[] {Directory, File});

        _autoMocker
            .Verify<IClipboardService>(m => m.SetFilesAsync(It.Is<IReadOnlyList<string>>(
                    l => l.Count == 2 && l.Contains(Directory) && l.Contains(File))),
                Times.Once);
    }

    [Fact]
    public async Task TestCut()
    {
        _autoMocker
            .Setup<IClipboardService, Task<bool>>(m => m.SetFilesAsync(
                It.IsAny<IReadOnlyList<string>>(), ClipboardDropEffect.Move))
            .ReturnsAsync(true);

        var service = _autoMocker.CreateInstance<WindowsClipboardOperationsService>();

        Assert.True(await service.CutFilesAsync(new[] {File}));

        _autoMocker
            .Verify<IClipboardService, Task<bool>>(m => m.SetFilesAsync(
                    It.Is<IReadOnlyList<string>>(l => l.Single() == File), ClipboardDropEffect.Move),
                Times.Once);
    }

    [Fact]
    public async Task TestCutEmptyDoesNotTouchClipboard()
    {
        var service = _autoMocker.CreateInstance<WindowsClipboardOperationsService>();

        Assert.False(await service.CutFilesAsync(new string[0]));

        _autoMocker
            .Verify<IClipboardService, Task<bool>>(m => m.SetFilesAsync(
                    It.IsAny<IReadOnlyList<string>>(), It.IsAny<ClipboardDropEffect>()),
                Times.Never);
    }

    [Fact]
    public async Task TestCutFailureIsReported()
    {
        _autoMocker
            .Setup<IClipboardService, Task<bool>>(m => m.SetFilesAsync(
                It.IsAny<IReadOnlyList<string>>(), ClipboardDropEffect.Move))
            .ReturnsAsync(false);

        var service = _autoMocker.CreateInstance<WindowsClipboardOperationsService>();

        Assert.False(await service.CutFilesAsync(new[] {File}));
    }

    [Fact]
    public async Task TestPasteCopy()
    {
        _autoMocker
            .Setup<IClipboardService, Task<ClipboardFilesSnapshot>>(m => m.GetFilesSnapshotAsync())
            .ReturnsAsync(new ClipboardFilesSnapshot(new[] {File}, ClipboardDropEffect.Copy));
        _autoMocker
            .Setup<IOperationsService, Task<bool>>(m => m.CopyAsync(It.IsAny<IReadOnlyList<string>>(), Directory))
            .ReturnsAsync(true);

        var service = _autoMocker.CreateInstance<WindowsClipboardOperationsService>();

        Assert.True(await service.PasteFilesAsync(Directory));

        _autoMocker
            .Verify<IOperationsService, Task<bool>>(m => m.CopyAsync(
                    It.Is<IReadOnlyList<string>>(l => l.Single() == File), Directory),
                Times.Once);
        _autoMocker
            .Verify<IOperationsService, Task<bool>>(m => m.MoveAsync(
                    It.IsAny<IReadOnlyList<string>>(), It.IsAny<string>()),
                Times.Never);
        _autoMocker
            .Verify<IClipboardService, Task<bool>>(m => m.ClearIfUnchangedAsync(
                    It.IsAny<ClipboardFilesSnapshot>()),
                Times.Never);
    }

    [Fact]
    public async Task TestPasteExternalMoveMovesAndClearsUnchangedClipboard()
    {
        var snapshot = new ClipboardFilesSnapshot(new[] {File}, ClipboardDropEffect.Move, 42);
        _autoMocker
            .Setup<IClipboardService, Task<ClipboardFilesSnapshot>>(m => m.GetFilesSnapshotAsync())
            .ReturnsAsync(snapshot);
        _autoMocker
            .Setup<IOperationsService, Task<bool>>(m => m.MoveAsync(It.IsAny<IReadOnlyList<string>>(), Directory))
            .ReturnsAsync(true);

        var service = _autoMocker.CreateInstance<WindowsClipboardOperationsService>();

        Assert.True(await service.PasteFilesAsync(Directory));

        _autoMocker
            .Verify<IOperationsService, Task<bool>>(m => m.MoveAsync(
                    It.Is<IReadOnlyList<string>>(l => l.Single() == File), Directory),
                Times.Once);
        _autoMocker
            .Verify<IClipboardService, Task<bool>>(m => m.ClearIfUnchangedAsync(snapshot), Times.Once);
        _autoMocker
            .Verify<IOperationsService, Task<bool>>(m => m.CopyAsync(
                    It.IsAny<IReadOnlyList<string>>(), It.IsAny<string>()),
                Times.Never);
    }

    [Fact]
    public async Task TestPasteFailedMoveKeepsClipboard()
    {
        _autoMocker
            .Setup<IClipboardService, Task<ClipboardFilesSnapshot>>(m => m.GetFilesSnapshotAsync())
            .ReturnsAsync(new ClipboardFilesSnapshot(new[] {File}, ClipboardDropEffect.Move));
        _autoMocker
            .Setup<IOperationsService, Task<bool>>(m => m.MoveAsync(It.IsAny<IReadOnlyList<string>>(), Directory))
            .ReturnsAsync(false);

        var service = _autoMocker.CreateInstance<WindowsClipboardOperationsService>();

        Assert.False(await service.PasteFilesAsync(Directory));

        _autoMocker
            .Verify<IClipboardService, Task<bool>>(m => m.ClearIfUnchangedAsync(
                    It.IsAny<ClipboardFilesSnapshot>()),
                Times.Never);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task TestPasteInvalidData(bool nullSnapshot)
    {
        _autoMocker
            .Setup<IClipboardService, Task<ClipboardFilesSnapshot>>(m => m.GetFilesSnapshotAsync())
            .ReturnsAsync(nullSnapshot ? null : ClipboardFilesSnapshot.Empty);

        var service = _autoMocker.CreateInstance<WindowsClipboardOperationsService>();

        Assert.False(await service.PasteFilesAsync(Directory));

        _autoMocker
            .Verify<IOperationsService, Task<bool>>(m => m.CopyAsync(
                    It.IsAny<IReadOnlyList<string>>(), It.IsAny<string>()),
                Times.Never);
        _autoMocker
            .Verify<IOperationsService, Task<bool>>(m => m.MoveAsync(
                    It.IsAny<IReadOnlyList<string>>(), It.IsAny<string>()),
                Times.Never);
    }
    [Theory]
    [InlineData(null, false)]
    [InlineData(new string[0], false)]
    [InlineData(new[] {"File"}, true)]
    public async Task TestCanPaste(string[] files, bool expected)
    {
        _autoMocker
            .Setup<IClipboardService, Task<IReadOnlyList<string>>>(m => m.GetFilesAsync())
            .ReturnsAsync(files);

        var clipboardOperationsService = _autoMocker.CreateInstance<WindowsClipboardOperationsService>();

        var actual = await clipboardOperationsService.CanPasteAsync();

        Assert.Equal(expected, actual);
    }

    [Theory]
    [InlineData(ClipboardDropEffect.Move)]
    [InlineData(ClipboardDropEffect.Copy)]
    public async Task TestPasteIntoSourceDirectoryIsRejectedBeforeQueuing(ClipboardDropEffect effect)
    {
        var source = File;
        _autoMocker
            .Setup<IClipboardService, Task<ClipboardFilesSnapshot>>(m => m.GetFilesSnapshotAsync())
            .ReturnsAsync(new ClipboardFilesSnapshot(new[] {source}, effect));

        var service = _autoMocker.CreateInstance<WindowsClipboardOperationsService>();

        await Assert.ThrowsAsync<System.IO.IOException>(() =>
            service.PasteFilesAsync(System.IO.Path.GetDirectoryName(source)));

        _autoMocker.Verify<IOperationsService, Task<bool>>(m => m.MoveAsync(
            It.IsAny<IReadOnlyList<string>>(), It.IsAny<string>()), Times.Never);
        _autoMocker.Verify<IOperationsService, Task<bool>>(m => m.CopyAsync(
            It.IsAny<IReadOnlyList<string>>(), It.IsAny<string>()), Times.Never);
        _autoMocker.Verify<IClipboardService, Task<bool>>(m => m.ClearIfUnchangedAsync(
            It.IsAny<ClipboardFilesSnapshot>()), Times.Never);
    }

    [Theory]
    [InlineData(ClipboardDropEffect.Move)]
    [InlineData(ClipboardDropEffect.Copy)]
    public async Task TestMissingSourceFailsBeforeQueuingAndKeepsClipboard(ClipboardDropEffect effect)
    {
        var missing = System.IO.Path.Combine(_root, "src", "gone");
        _autoMocker
            .Setup<IClipboardService, Task<ClipboardFilesSnapshot>>(m => m.GetFilesSnapshotAsync())
            .ReturnsAsync(new ClipboardFilesSnapshot(new[] {missing}, effect));

        var service = _autoMocker.CreateInstance<WindowsClipboardOperationsService>();

        await Assert.ThrowsAsync<System.IO.FileNotFoundException>(() => service.PasteFilesAsync(Directory));

        _autoMocker.Verify<IOperationsService, Task<bool>>(m => m.MoveAsync(
            It.IsAny<IReadOnlyList<string>>(), It.IsAny<string>()), Times.Never);
        _autoMocker.Verify<IOperationsService, Task<bool>>(m => m.CopyAsync(
            It.IsAny<IReadOnlyList<string>>(), It.IsAny<string>()), Times.Never);
        _autoMocker.Verify<IClipboardService, Task<bool>>(m => m.ClearIfUnchangedAsync(
            It.IsAny<ClipboardFilesSnapshot>()), Times.Never);
    }
}