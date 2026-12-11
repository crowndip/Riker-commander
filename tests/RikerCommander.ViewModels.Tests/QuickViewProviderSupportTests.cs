using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using RikerCommander.ViewModels.Implementations.MainWindow;
using Xunit;

namespace RikerCommander.ViewModels.Tests;

public sealed class QuickViewProviderSupportTests
{
    [Fact]
    public void RegistryParsesOrderedViewerProvidersAndIgnoresInvalidEntries()
    {
        var executable = Path.Combine(Path.GetPathRoot(Path.GetTempPath())!, "tools", "previewer");
        var providers = QuickViewProviderRegistry.Parse(new[]
        {
            "# disabled",
            $"viewer|Documents|*.docx;*.odt|{executable}",
            $"content|Metadata|*.pdf|{executable}",
            "viewer|Relative|*.pdf|relative-tool",
            $"viewer|Fallback|*|{executable}"
        });

        Assert.Equal(2, providers.Count);
        Assert.Equal("Documents", providers[0].Name);
        Assert.True(providers[0].Matches("REPORT.DOCX"));
        Assert.True(providers[0].Matches("letter.odt"));
        Assert.False(providers[0].Matches("report.pdf"));
        Assert.Equal("Fallback", providers[1].Name);
    }

    [Theory]
    [InlineData("invoice-2026.pdf", "invoice-????.pdf", true)]
    [InlineData("invoice-26.pdf", "invoice-????.pdf", false)]
    [InlineData("PHOTO.JPG", "*.jpg", true)]
    [InlineData("folder/photo.jpg", "*.jpg", true)]
    [InlineData("photo.jpeg", "*.jpg", false)]
    public void WildcardMatchingUsesTotalCommanderStyleMasks(string value, string pattern, bool expected)
    {
        Assert.Equal(expected, QuickViewProviderDefinition.WildcardMatches(Path.GetFileName(value), pattern));
    }

    [Fact]
    public void ProviderProcessReceivesSelectedPathAsExactlyOneArgument()
    {
        var root = Path.Combine(Path.GetTempPath(), "riker quick view");
        var selected = Path.Combine(root, "report; rm -rf.txt");
        var executable = Path.Combine(root, "provider executable");
        var provider = new QuickViewProviderDefinition("Safe", new[] {"*.txt"}, executable);

        var startInfo = QuickViewProviderRunner.CreateStartInfo(provider, selected);

        Assert.False(startInfo.UseShellExecute);
        Assert.Single(startInfo.ArgumentList);
        Assert.Equal(Path.GetFullPath(selected), startInfo.ArgumentList[0]);
        Assert.Equal(executable, startInfo.FileName);
        Assert.Equal("1", startInfo.Environment["RIKER_COMMANDER_QUICK_VIEW"]);
    }

    [Fact]
    public async Task WordOpenXmlPreviewExtractsDocumentTextWithoutExpandingToDisk()
    {
        var directory = Directory.CreateTempSubdirectory("riker-quick-view-");
        var path = Path.Combine(directory.FullName, "sample.docx");
        try
        {
            await using (var stream = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            using (var archive = new ZipArchive(stream, ZipArchiveMode.Create))
            {
                var entry = archive.CreateEntry("word/document.xml");
                await using var content = entry.Open();
                var xml = "<?xml version=\"1.0\" encoding=\"utf-8\"?>" +
                          "<w:document xmlns:w=\"urn:test\"><w:body>" +
                          "<w:p><w:r><w:t>Hello</w:t></w:r><w:r><w:t>Riker</w:t></w:r></w:p>" +
                          "<w:p><w:r><w:t>Commander</w:t></w:r></w:p>" +
                          "</w:body></w:document>";
                var bytes = Encoding.UTF8.GetBytes(xml);
                await content.WriteAsync(bytes);
            }

            var result = await OfficeDocumentQuickView.ReadAsync(path, CancellationToken.None);

            Assert.NotNull(result);
            Assert.Equal("Word Open XML", result.Format);
            Assert.Contains("Hello Riker", result.Content);
            Assert.Contains("Commander", result.Content);
            Assert.Empty(Directory.EnumerateDirectories(directory.FullName));
        }
        finally
        {
            directory.Delete(true);
        }
    }

    [Fact]
    public async Task OpenDocumentPreviewRejectsOversizedXmlEntryBeforeReadingIt()
    {
        var directory = Directory.CreateTempSubdirectory("riker-quick-view-");
        var path = Path.Combine(directory.FullName, "oversized.odt");
        try
        {
            await using (var stream = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            using (var archive = new ZipArchive(stream, ZipArchiveMode.Create))
            {
                var entry = archive.CreateEntry("content.xml", CompressionLevel.NoCompression);
                await using var content = entry.Open();
                var buffer = Enumerable.Repeat((byte)'x', 9 * 1024 * 1024).ToArray();
                await content.WriteAsync(buffer);
            }

            var exception = await Assert.ThrowsAsync<InvalidDataException>(() =>
                OfficeDocumentQuickView.ReadAsync(path, CancellationToken.None));

            Assert.Contains("8 MiB", exception.Message);
        }
        finally
        {
            directory.Delete(true);
        }
    }
}
