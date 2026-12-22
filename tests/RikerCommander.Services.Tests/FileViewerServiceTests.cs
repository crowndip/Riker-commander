using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using RikerCommander.Services.Abstractions;
using RikerCommander.Services.Abstractions.Models.Viewer;
using Moq;
using Xunit;

namespace RikerCommander.Services.Tests;

public sealed class FileViewerServiceTests
{
    [Fact]
    public async Task ReadPageAsyncReadsOnlyRequestedWindow()
    {
        var bytes = Enumerable.Range(0, 100).Select(value => (byte) value).ToArray();
        var service = CreateService(bytes);

        var page = await service.ReadPageAsync("file.bin", 32, 16, FileViewerMode.Hex);

        Assert.Equal(32, page.Offset);
        Assert.Equal(16, page.BytesRead);
        Assert.Equal(100, page.FileLength);
        Assert.True(page.HasPreviousPage);
        Assert.True(page.HasNextPage);
        Assert.Contains("0000000000000020", page.Content);
        Assert.Contains("20 21 22 23", page.Content);
    }

    [Fact]
    public async Task ReadPageAsyncDetectsAndRemovesUtf8Bom()
    {
        var preamble = Encoding.UTF8.GetPreamble();
        var body = Encoding.UTF8.GetBytes("hello λ");
        var service = CreateService(preamble.Concat(body).ToArray());

        var page = await service.ReadPageAsync("file.txt", 0, 1024, FileViewerMode.Text);

        Assert.Equal("hello λ", page.Content);
        Assert.Equal("utf-8", page.EncodingName);
        Assert.False(page.IsProbablyBinary);
    }

    [Fact]
    public async Task ReadPageAsyncSupportsExplicitLatin1Encoding()
    {
        var service = CreateService(new byte[] {0x63, 0x61, 0x66, 0xE9});

        var page = await service.ReadPageAsync(
            "file.txt", 0, 1024, FileViewerMode.Text, "iso-8859-1");

        Assert.Equal("café", page.Content);
        Assert.Equal("iso-8859-1", page.EncodingName);
        Assert.False(page.IsProbablyBinary);
    }

    [Fact]
    public async Task ReadPageAsyncSupportsExplicitAsciiEncoding()
    {
        var service = CreateService(Encoding.ASCII.GetBytes("plain ASCII text"));

        var page = await service.ReadPageAsync(
            "file.txt", 0, 1024, FileViewerMode.Text, "us-ascii");

        Assert.Equal("plain ASCII text", page.Content);
        Assert.Equal("us-ascii", page.EncodingName);
    }

    [Fact]
    public async Task ReadPageAsyncSupportsExplicitWindows1252Encoding()
    {
        var service = CreateService(new byte[] {0x50, 0x72, 0x69, 0x63, 0x65, 0x3A, 0x20, 0x80});

        var page = await service.ReadPageAsync(
            "file.txt", 0, 1024, FileViewerMode.Text, "windows-1252");

        Assert.Equal("Price: €", page.Content);
        Assert.Equal("windows-1252", page.EncodingName);
        Assert.False(page.IsProbablyBinary);
    }

    [Fact]
    public async Task ReadPageAsyncSupportsExplicitWindows1251Encoding()
    {
        var service = CreateService(new byte[] {0xCF, 0xF0, 0xE8, 0xE2, 0xE5, 0xF2});

        var page = await service.ReadPageAsync(
            "file.txt", 0, 1024, FileViewerMode.Text, "windows-1251");

        Assert.Equal("Привет", page.Content);
        Assert.Equal("windows-1251", page.EncodingName);
        Assert.False(page.IsProbablyBinary);
    }

    [Fact]
    public async Task ReadPageAsyncSupportsExplicitWindows1250Encoding()
    {
        var service = CreateService(new byte[] {0xA3});

        var page = await service.ReadPageAsync(
            "file.txt", 0, 1024, FileViewerMode.Text, "windows-1250");

        Assert.Equal("Ł", page.Content);
        Assert.False(page.IsProbablyBinary);
    }

    [Theory]
    [InlineData("iso-8859-2", new byte[] {0xA3}, "Ł")]
    [InlineData("iso-8859-15", new byte[] {0xA4}, "€")]
    [InlineData("koi8-r", new byte[] {0xC1}, "а")]
    [InlineData("shift_jis", new byte[] {0x82, 0xA0}, "あ")]
    [InlineData("euc-jp", new byte[] {0xA4, 0xA2}, "あ")]
    [InlineData("gb2312", new byte[] {0xD6, 0xD0}, "中")]
    [InlineData("big5", new byte[] {0xA4, 0xA4}, "中")]
    [InlineData("euc-kr", new byte[] {0xB0, 0xA1}, "가")]
    public async Task ReadPageAsyncSupportsAdditionalLegacyEncodings(string encoding, byte[] bytes, string expected)
    {
        var service = CreateService(bytes);

        var page = await service.ReadPageAsync("file.txt", 0, 1024, FileViewerMode.Text, encoding);

        Assert.Equal(expected, page.Content);
    }

    [Fact]
    public async Task ReadPageAsyncSupportsExplicitDosCyrillicEncoding()
    {
        var service = CreateService(new byte[] {0x80, 0x81, 0x82});

        var page = await service.ReadPageAsync(
            "file.txt", 0, 1024, FileViewerMode.Text, "ibm866");

        Assert.Equal("АБВ", page.Content);
        Assert.False(page.IsProbablyBinary);
    }

    [Theory]
    [InlineData("ibm737", 737, "α")]
    [InlineData("ibm775", 775, "ā")]
    [InlineData("ibm855", 855, "а")]
    [InlineData("ibm857", 857, "ç")]
    [InlineData("ibm858", 858, "€")]
    [InlineData("ibm860", 860, "ã")]
    [InlineData("ibm861", 861, "ð")]
    [InlineData("ibm863", 863, "é")]
    [InlineData("ibm865", 865, "æ")]
    [InlineData("ibm869", 869, "α")]
    [InlineData("iso-8859-3", 28593, "Ħ")]
    [InlineData("iso-8859-4", 28594, "Ā")]
    [InlineData("iso-8859-6", 28596, "مرحبا")]
    [InlineData("iso-8859-8", 28598, "שלום")]
    [InlineData("iso-8859-13", 28603, "Ą")]
    public async Task ReadPageAsyncSupportsAdditionalDosAndIsoEncodings(
        string encodingName, int codePage, string text)
    {
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
        var encoding = Encoding.GetEncoding(codePage);
        var bytes = encoding.GetBytes(text);
        Assert.Equal(text, encoding.GetString(bytes));
        var service = CreateService(bytes);

        var page = await service.ReadPageAsync("file.txt", 0, 1024, FileViewerMode.Text, encodingName);

        Assert.Equal(text, page.Content);
    }

    [Fact]
    public async Task ReadPageAsyncFlagsBinaryDataAndSupportsHexView()
    {
        var service = CreateService(new byte[] {0x41, 0x00, 0x42, 0xFF});

        var page = await service.ReadPageAsync("file.bin", 0, 4, FileViewerMode.Hex);

        Assert.True(page.IsProbablyBinary);
        Assert.Contains("41 00 42 FF", page.Content);
        Assert.Contains("|A.B.|", page.Content);
    }

    [Fact]
    public async Task ReadPageAsyncKeepsUtf8CharactersWholeAcrossPageBoundaries()
    {
        var service = CreateService(Encoding.UTF8.GetBytes("abc€xyz"));

        var first = await service.ReadPageAsync("file.txt", 0, 5, FileViewerMode.Text);
        var second = await service.ReadPageAsync(
            "file.txt",
            first.Offset + first.BytesRead,
            5,
            FileViewerMode.Text);

        Assert.Equal("abc", first.Content);
        Assert.Equal(3, first.BytesRead);
        Assert.Equal("€xy", second.Content);
        Assert.DoesNotContain('\uFFFD', first.Content + second.Content);
    }

    [Fact]
    public async Task ReadPageAsyncInfersBomlessUtf16AndDoesNotFlagItAsBinary()
    {
        var service = CreateService(new UnicodeEncoding(false, false).GetBytes("hello world"));

        var page = await service.ReadPageAsync("file.txt", 0, 1024, FileViewerMode.Text);

        Assert.Equal("hello world", page.Content);
        Assert.Equal("utf-16", page.EncodingName);
        Assert.False(page.IsProbablyBinary);
    }

    [Fact]
    public async Task ReadPageAsyncRejectsUnboundedPageSize()
    {
        var service = CreateService(Array.Empty<byte>());

        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() =>
            service.ReadPageAsync(
                "file.bin",
                0,
                FileViewerService.MaximumPageSize + 1,
                FileViewerMode.Text));
    }

    [Fact]
    public async Task ReadPageAsyncHonoursPreCancellation()
    {
        var service = CreateService(Encoding.UTF8.GetBytes("content"));
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();

        await Assert.ThrowsAsync<OperationCanceledException>(() =>
            service.ReadPageAsync(
                "file.txt",
                0,
                1024,
                FileViewerMode.Text,
                cancellationToken: cancellation.Token));
    }

    [Fact]
    public void FindInPageReturnsOrdinalMatchesAndCapsResults()
    {
        var service = CreateService(Array.Empty<byte>());

        var insensitive = service.FindInPage("Alpha alpha ALPHA", "alpha", false);
        var sensitive = service.FindInPage("Alpha alpha ALPHA", "alpha", true);
        var capped = service.FindInPage("aaaa", "a", true, 2);

        Assert.Equal(new[] {0, 6, 12}, insensitive.CharacterOffsets);
        Assert.Equal(new[] {6}, sensitive.CharacterOffsets);
        Assert.Equal(new[] {0, 1}, capped.CharacterOffsets);
        Assert.True(capped.WasTruncated);
    }

    [Fact]
    public async Task FindNextAsyncFindsTextThatCrossesAReadWindow()
    {
        var text = new string('a', 30) + "needle" + new string('z', 30);
        var service = CreateService(Encoding.UTF8.GetBytes(text));

        var hit = await service.FindNextAsync(
            "file.txt",
            "needle",
            0,
            32,
            true,
            wrap: false);

        Assert.NotNull(hit);
        Assert.Equal(30, hit.ByteOffset);
        Assert.Equal("needle", hit.Page.Content.Substring(hit.CharacterOffset, hit.CharacterLength));
        Assert.False(hit.Wrapped);
    }

    [Fact]
    public async Task FindNextAsyncCanWrapAndSearchCaseInsensitively()
    {
        var service = CreateService(Encoding.UTF8.GetBytes("prefix TARGET suffix"));

        var hit = await service.FindNextAsync(
            "file.txt",
            "target",
            15,
            32,
            false,
            wrap: true);

        Assert.NotNull(hit);
        Assert.Equal(7, hit.ByteOffset);
        Assert.True(hit.Wrapped);
    }

    [Fact]
    public async Task FindNextAsyncHonoursPreCancellation()
    {
        var service = CreateService(Encoding.UTF8.GetBytes("content"));
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();

        await Assert.ThrowsAsync<OperationCanceledException>(() => service.FindNextAsync(
            "file.txt",
            "content",
            0,
            64,
            true,
            cancellationToken: cancellation.Token));
    }

    private static FileViewerService CreateService(byte[] bytes)
    {
        var fileService = new Mock<IFileService>();
        fileService
            .Setup(service => service.OpenRead(It.IsAny<string>()))
            .Returns(() => new MemoryStream(bytes, false));
        return new FileViewerService(fileService.Object);
    }
}
