using System;
using System.IO;
using System.Linq;
using RikerCommander.ViewModels.Implementations.MainWindow;
using Xunit;

namespace RikerCommander.ViewModels.Tests;

public sealed class ThumbnailProviderSupportTests
{
    [Fact]
    public void RegistryParsesOrderedThumbnailProvidersAndIgnoresOtherKinds()
    {
        var executable = Path.Combine(Path.GetPathRoot(Path.GetTempPath())!, "tools", "thumbnailer");
        var providers = ThumbnailProviderRegistry.Parse(new[]
        {
            "# disabled",
            $"thumbnail|Documents|*.pdf;*.docx|{executable}",
            $"viewer|Text|*.pdf|{executable}",
            "thumbnail|Relative|*.pdf|relative-tool",
            $"thumbnail|Fallback|*|{executable}"
        });

        Assert.Equal(2, providers.Count);
        Assert.Equal("Documents", providers[0].Name);
        Assert.True(providers[0].Matches("REPORT.PDF"));
        Assert.True(providers[0].Matches("proposal.docx"));
        Assert.False(providers[0].Matches("photo.jpg"));
        Assert.Equal("Fallback", providers[1].Name);
    }

    [Fact]
    public void ProviderProcessUsesOneArgumentAndDeclaresBoundedImageContract()
    {
        var root = Path.Combine(Path.GetTempPath(), "riker thumbnails");
        var selected = Path.Combine(root, "report; rm -rf.pdf");
        var executable = Path.Combine(root, "provider executable");
        var provider = new ThumbnailProviderDefinition("Safe", new[] {"*.pdf"}, executable);

        var startInfo = ThumbnailProviderRunner.CreateStartInfo(provider, selected);

        Assert.False(startInfo.UseShellExecute);
        Assert.Single(startInfo.ArgumentList);
        Assert.Equal(Path.GetFullPath(selected), startInfo.ArgumentList[0]);
        Assert.Equal(executable, startInfo.FileName);
        Assert.Equal("1", startInfo.Environment["RIKER_COMMANDER_THUMBNAIL"]);
        Assert.Equal("256", startInfo.Environment["RIKER_COMMANDER_THUMBNAIL_WIDTH"]);
        Assert.Equal("256", startInfo.Environment["RIKER_COMMANDER_THUMBNAIL_HEIGHT"]);
        Assert.Equal("image/*", startInfo.Environment["RIKER_COMMANDER_OUTPUT_FORMAT"]);
    }

    [Fact]
    public void CacheEvictsLeastRecentlyUsedEntriesAndReturnsImmutableCopies()
    {
        var directory = Directory.CreateTempSubdirectory("riker-thumbnail-cache-");
        try
        {
            var first = CreateFile(directory.FullName, "first.pdf", 1);
            var second = CreateFile(directory.FullName, "second.pdf", 2);
            var third = CreateFile(directory.FullName, "third.pdf", 3);
            var cache = new ThumbnailMemoryCache(maximumEntries: 2, maximumBytes: 32);

            cache.Add(first, new byte[] {1, 1, 1});
            cache.Add(second, new byte[] {2, 2, 2});
            Assert.True(cache.TryGet(first, out var firstBytes));
            firstBytes[0] = 9;
            cache.Add(third, new byte[] {3, 3, 3});

            Assert.False(cache.TryGet(second, out _));
            Assert.True(cache.TryGet(first, out var cachedFirst));
            Assert.Equal(new byte[] {1, 1, 1}, cachedFirst);
            Assert.True(cache.TryGet(third, out _));
            Assert.Equal(2, cache.Count);
            Assert.Equal(6L, cache.TotalBytes);
        }
        finally
        {
            directory.Delete(true);
        }
    }

    [Fact]
    public void CacheInvalidatesEntryWhenSourceMetadataChanges()
    {
        var directory = Directory.CreateTempSubdirectory("riker-thumbnail-cache-");
        try
        {
            var path = CreateFile(directory.FullName, "document.pdf", 4);
            var cache = new ThumbnailMemoryCache();
            cache.Add(path, new byte[] {7, 8, 9});
            Assert.True(cache.TryGet(path, out _));

            File.AppendAllText(path, "changed");

            Assert.False(cache.TryGet(path, out _));
        }
        finally
        {
            directory.Delete(true);
        }
    }

    private static string CreateFile(string directory, string name, int length)
    {
        var path = Path.Combine(directory, name);
        File.WriteAllBytes(path, Enumerable.Repeat((byte)length, length).ToArray());
        return path;
    }
}