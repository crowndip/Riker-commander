using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using RikerCommander.Avalonia.Interfaces;
using RikerCommander.Services.Abstractions.Operations;
using RikerCommander.Services.Environment.Interfaces;
using Moq;
using Moq.AutoMock;
using Xunit;

namespace RikerCommander.Services.AllPlatforms.Tests;

public class UnixClipboardOperationsServiceTests : System.IDisposable
{
    private readonly string _root =
        System.IO.Path.Combine(System.IO.Path.GetTempPath(), "RikerUnixClip_" + System.Guid.NewGuid().ToString("N"));

    private readonly string _source;
    private readonly string _other;
    private readonly string Directory;

    private readonly AutoMocker _autoMocker;

    public UnixClipboardOperationsServiceTests()
    {
        _autoMocker = new AutoMocker();
        Directory = System.IO.Path.Combine(_root, "dest");
        System.IO.Directory.CreateDirectory(Directory);
        System.IO.Directory.CreateDirectory(System.IO.Path.Combine(_root, "src"));
        _source = System.IO.Path.Combine(_root, "src", "file.txt");
        _other = System.IO.Path.Combine(_root, "src", "other.txt");
        System.IO.File.WriteAllText(_source, "a");
        System.IO.File.WriteAllText(_other, "b");
    }

    public void Dispose() => System.IO.Directory.Delete(_root, true);

    [Theory]
    [InlineData("file.txt", "file://file.txt")]
    [InlineData("file42.txt", "file://file42.txt")]
    public async Task TestCopy(string sourceFilePath, string clipboardString)
    {
        _autoMocker
            .Setup<IClipboardService>(m => m.SetTextAsync(clipboardString))
            .Verifiable();
        _autoMocker
            .Setup<IEnvironmentService, string>(m => m.NewLine)
            .Returns(System.Environment.NewLine);

        var clipboardOperationsService = _autoMocker.CreateInstance<UnixClipboardOperationsService>();

        await clipboardOperationsService.CopyFilesAsync(new[] {sourceFilePath});

        _autoMocker
            .Verify<IClipboardService>(m => m.SetTextAsync(clipboardString), Times.Once);
    }

    [Theory]
    [InlineData("file.txt")]
    [InlineData("file42.txt")]
    public async Task TestPaste(string fileName)
    {
        var sourceFilePath = System.IO.Path.Combine(_root, "src", fileName);
        System.IO.File.WriteAllText(sourceFilePath, "a");
        var clipboardString = "file://" + sourceFilePath;

        _autoMocker
            .Setup<IClipboardService, Task<string>>(m => m.GetTextAsync())
            .ReturnsAsync(clipboardString);
        _autoMocker
            .Setup<IOperationsService>(m => m.CopyAsync(new[] {sourceFilePath}, Directory))
            .Verifiable();

        var clipboardOperationsService = _autoMocker.CreateInstance<UnixClipboardOperationsService>();

        await clipboardOperationsService.PasteFilesAsync(Directory);

        _autoMocker
            .Verify<IOperationsService>(m => m.CopyAsync(new[] {sourceFilePath}, Directory), Times.Once);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" ")]
    [InlineData(" \t   \t\n")]
    [InlineData("test")]
    public async Task TestPasteInvalidData(string text)
    {
        _autoMocker
            .Setup<IClipboardService, Task<string>>(m => m.GetTextAsync())
            .ReturnsAsync(text);

        var clipboardOperationsService = _autoMocker.CreateInstance<UnixClipboardOperationsService>();

        await clipboardOperationsService.PasteFilesAsync(Directory);

        _autoMocker
            .Verify<IOperationsService>(m => m.CopyAsync(It.IsAny<IReadOnlyList<string>>(), Directory),
                Times.Never);
    }

    [Theory]
    [InlineData("file://file.txt", true)]
    [InlineData("file://file42.txt", true)]
    [InlineData(null, false)]
    [InlineData("", false)]
    [InlineData(" ", false)]
    [InlineData(" \t   \t\n", false)]
    [InlineData("test", false)]
    public async Task TestCanPaste(string clipboardString, bool expected)
    {

        _autoMocker
            .Setup<IClipboardService, Task<string>>(m => m.GetTextAsync())
            .ReturnsAsync(clipboardString);

        var clipboardOperationsService = _autoMocker.CreateInstance<UnixClipboardOperationsService>();

        var canPaste = await clipboardOperationsService.CanPasteAsync();

        Assert.Equal(expected, canPaste);
    }

    [Fact]
    public async Task TestCutThenPasteMovesAndClearsUnchangedClipboard()
    {
        var text = "file://" + _source;
        _autoMocker
            .Setup<IEnvironmentService, string>(m => m.NewLine)
            .Returns(System.Environment.NewLine);
        _autoMocker
            .Setup<IClipboardService, Task<string>>(m => m.GetTextAsync())
            .ReturnsAsync(text);
        _autoMocker
            .Setup<IOperationsService, Task<bool>>(m => m.MoveAsync(It.IsAny<IReadOnlyList<string>>(), Directory))
            .ReturnsAsync(true);

        var service = _autoMocker.CreateInstance<UnixClipboardOperationsService>();

        Assert.True(await service.CutFilesAsync(new[] {_source}));
        Assert.True(await service.PasteFilesAsync(Directory));

        _autoMocker
            .Verify<IOperationsService, Task<bool>>(m => m.MoveAsync(
                    It.Is<IReadOnlyList<string>>(l => l.Single() == _source), Directory),
                Times.Once);
        _autoMocker
            .Verify<IOperationsService, Task<bool>>(m => m.CopyAsync(
                    It.IsAny<IReadOnlyList<string>>(), It.IsAny<string>()),
                Times.Never);
        _autoMocker.Verify<IClipboardService>(m => m.SetTextAsync(string.Empty), Times.Once);

        // The cut intent is consumed: a second paste is a plain copy.
        await service.PasteFilesAsync(Directory);

        _autoMocker
            .Verify<IOperationsService, Task<bool>>(m => m.CopyAsync(
                    It.IsAny<IReadOnlyList<string>>(), Directory),
                Times.Once);
    }

    [Fact]
    public async Task TestStaleCutIsIgnoredWhenClipboardChanged()
    {
        _autoMocker
            .Setup<IEnvironmentService, string>(m => m.NewLine)
            .Returns(System.Environment.NewLine);
        _autoMocker
            .Setup<IClipboardService, Task<string>>(m => m.GetTextAsync())
            .ReturnsAsync("file://" + _other);

        var service = _autoMocker.CreateInstance<UnixClipboardOperationsService>();

        await service.CutFilesAsync(new[] {_source});
        await service.PasteFilesAsync(Directory);

        _autoMocker
            .Verify<IOperationsService, Task<bool>>(m => m.MoveAsync(
                    It.IsAny<IReadOnlyList<string>>(), It.IsAny<string>()),
                Times.Never);
        _autoMocker
            .Verify<IOperationsService, Task<bool>>(m => m.CopyAsync(
                    It.Is<IReadOnlyList<string>>(l => l.Single() == _other), Directory),
                Times.Once);
    }

    [Fact]
    public async Task TestFailedMoveKeepsCutClipboard()
    {
        _autoMocker
            .Setup<IEnvironmentService, string>(m => m.NewLine)
            .Returns(System.Environment.NewLine);
        _autoMocker
            .Setup<IClipboardService, Task<string>>(m => m.GetTextAsync())
            .ReturnsAsync("file://" + _source);
        _autoMocker
            .Setup<IOperationsService, Task<bool>>(m => m.MoveAsync(It.IsAny<IReadOnlyList<string>>(), Directory))
            .ReturnsAsync(false);

        var service = _autoMocker.CreateInstance<UnixClipboardOperationsService>();

        await service.CutFilesAsync(new[] {_source});

        Assert.False(await service.PasteFilesAsync(Directory));

        _autoMocker.Verify<IClipboardService>(m => m.SetTextAsync(string.Empty), Times.Never);
    }

    [Fact]
    public async Task TestCutEmptyReturnsFalse()
    {
        var service = _autoMocker.CreateInstance<UnixClipboardOperationsService>();

        Assert.False(await service.CutFilesAsync(new string[0]));
    }

    [Fact]
    public async Task TestCutPasteIntoSourceDirectoryIsRejectedBeforeQueuing()
    {
        var source = _source;
        _autoMocker
            .Setup<IEnvironmentService, string>(m => m.NewLine)
            .Returns(System.Environment.NewLine);
        _autoMocker
            .Setup<IClipboardService, Task<string>>(m => m.GetTextAsync())
            .ReturnsAsync("file://" + source);

        var service = _autoMocker.CreateInstance<UnixClipboardOperationsService>();

        await service.CutFilesAsync(new[] {source});
        await Assert.ThrowsAsync<System.IO.IOException>(() =>
            service.PasteFilesAsync(System.IO.Path.GetDirectoryName(source)));

        _autoMocker.Verify<IOperationsService, Task<bool>>(m => m.MoveAsync(
            It.IsAny<IReadOnlyList<string>>(), It.IsAny<string>()), Times.Never);
        _autoMocker.Verify<IOperationsService, Task<bool>>(m => m.CopyAsync(
            It.IsAny<IReadOnlyList<string>>(), It.IsAny<string>()), Times.Never);
        _autoMocker.Verify<IClipboardService>(m => m.SetTextAsync(string.Empty), Times.Never);
    }

    [Fact]
    public async Task TestMissingSourceFailsBeforeQueuingAndKeepsCutClipboard()
    {
        var missing = System.IO.Path.Combine(_root, "src", "gone.txt");
        _autoMocker
            .Setup<IEnvironmentService, string>(m => m.NewLine)
            .Returns(System.Environment.NewLine);
        _autoMocker
            .Setup<IClipboardService, Task<string>>(m => m.GetTextAsync())
            .ReturnsAsync("file://" + missing);

        var service = _autoMocker.CreateInstance<UnixClipboardOperationsService>();

        await service.CutFilesAsync(new[] {missing});
        await Assert.ThrowsAsync<System.IO.FileNotFoundException>(() => service.PasteFilesAsync(Directory));

        _autoMocker.Verify<IOperationsService, Task<bool>>(m => m.MoveAsync(
            It.IsAny<IReadOnlyList<string>>(), It.IsAny<string>()), Times.Never);
        _autoMocker.Verify<IOperationsService, Task<bool>>(m => m.CopyAsync(
            It.IsAny<IReadOnlyList<string>>(), It.IsAny<string>()), Times.Never);
        _autoMocker.Verify<IClipboardService>(m => m.SetTextAsync(string.Empty), Times.Never);
    }
}