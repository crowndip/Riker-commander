using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Avalonia.Input;
using RikerCommander.Avalonia.Implementations;
using RikerCommander.Avalonia.Interfaces;
using RikerCommander.Ui.Tests.Common;
using Xunit;

namespace RikerCommander.Ui.Tests.Flows;

// Runs against the headless Avalonia clipboard (in-memory), so the real system clipboard is never touched.
public class ClipboardInteropFlow : IDisposable
{
    private static readonly DataFormat<byte[]> PreferredDropEffect =
        DataFormat.CreateBytesPlatformFormat("Preferred DropEffect");

    private readonly string _directory =
        Path.Combine(Path.GetTempPath(), "RikerClipboard_" + Guid.NewGuid().ToString("N"));

    private readonly ClipboardService _service = new();

    public ClipboardInteropFlow()
    {
        Directory.CreateDirectory(_directory);
    }

    public void Dispose()
    {
        try
        {
            AvaloniaApp.GetMainWindow().Clipboard?.ClearAsync().GetAwaiter().GetResult();
        }
        finally
        {
            Directory.Delete(_directory, true);
        }
    }

    [Theory]
    [InlineData(ClipboardDropEffect.Move, 2)]
    [InlineData(ClipboardDropEffect.Copy, 1)]
    public async Task FilesAndDropEffectRoundTripWithExactRawBytes(ClipboardDropEffect effect, int expectedValue)
    {
        var first = CreateFile("a.txt");
        var second = CreateFile("b.txt");

        Assert.True(await _service.SetFilesAsync(new[] {first, second}, effect));

        var snapshot = await _service.GetFilesSnapshotAsync();
        Assert.Equal(effect, snapshot.Effect);
        Assert.Equal(new[] {first, second}, snapshot.Files.OrderBy(f => f));

        var raw = await ReadRawDropEffectAsync();
        Assert.Equal(BitConverter.GetBytes(expectedValue), raw);

        // The plain file API used elsewhere must keep working on the same payload.
        Assert.Equal(new[] {first, second}, (await _service.GetFilesAsync()).OrderBy(f => f));
    }

    [Fact]
    public async Task FilesWithoutDropEffectAreReadAsCopy()
    {
        var file = CreateFile("plain.txt");
        await _service.SetFilesAsync(new[] {file});

        var snapshot = await _service.GetFilesSnapshotAsync();

        Assert.Equal(ClipboardDropEffect.Copy, snapshot.Effect);
        Assert.Equal(file, Assert.Single(snapshot.Files));
    }

    [Fact]
    public async Task SettingMissingFilesFailsAndKeepsClipboard()
    {
        var file = CreateFile("keep.txt");
        await _service.SetFilesAsync(new[] {file}, ClipboardDropEffect.Copy);

        var result = await _service.SetFilesAsync(
            new[] {Path.Combine(_directory, "missing.txt")}, ClipboardDropEffect.Move);

        Assert.False(result);
        Assert.Equal(file, Assert.Single((await _service.GetFilesSnapshotAsync()).Files));
    }

    [Fact]
    public async Task ClearIfUnchangedClearsMatchingClipboard()
    {
        var file = CreateFile("cut.txt");
        await _service.SetFilesAsync(new[] {file}, ClipboardDropEffect.Move);
        var snapshot = await _service.GetFilesSnapshotAsync();

        Assert.True(await _service.ClearIfUnchangedAsync(snapshot));

        Assert.Empty((await _service.GetFilesSnapshotAsync()).Files);
    }

    [Fact]
    public async Task ClearIfUnchangedDoesNotEraseNewerFiles()
    {
        var cut = CreateFile("cut.txt");
        var newer = CreateFile("newer.txt");
        await _service.SetFilesAsync(new[] {cut}, ClipboardDropEffect.Move);
        var stale = await _service.GetFilesSnapshotAsync();

        await _service.SetFilesAsync(new[] {newer}, ClipboardDropEffect.Copy);

        Assert.False(await _service.ClearIfUnchangedAsync(stale));

        var current = await _service.GetFilesSnapshotAsync();
        Assert.Equal(newer, Assert.Single(current.Files));
        Assert.Equal(ClipboardDropEffect.Copy, current.Effect);
    }

    [Fact]
    public async Task ClearIfUnchangedDoesNotEraseNewerText()
    {
        var cut = CreateFile("cut.txt");
        await _service.SetFilesAsync(new[] {cut}, ClipboardDropEffect.Move);
        var stale = await _service.GetFilesSnapshotAsync();

        await _service.SetTextAsync("newer text");

        Assert.False(await _service.ClearIfUnchangedAsync(stale));
        Assert.Equal("newer text", await _service.GetTextAsync());
    }

    private string CreateFile(string name)
    {
        var path = Path.Combine(_directory, name);
        File.WriteAllText(path, name);

        return path;
    }

    private static async Task<byte[]> ReadRawDropEffectAsync()
    {
        var clipboard = AvaloniaApp.GetMainWindow().Clipboard;
        using var data = await clipboard.TryGetDataAsync();
        Assert.NotNull(data);
        foreach (var item in data.Items)
        {
            if (item.Formats.Contains(PreferredDropEffect))
            {
                return await item.TryGetRawAsync(PreferredDropEffect) as byte[];
            }
        }

        return null;
    }
}
