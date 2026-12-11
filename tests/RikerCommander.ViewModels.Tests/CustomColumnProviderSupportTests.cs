using System;
using System.IO;
using System.Linq;
using RikerCommander.ViewModels.Implementations.MainWindow;
using Xunit;

namespace RikerCommander.ViewModels.Tests;

public sealed class CustomColumnProviderSupportTests
{
    [Fact]
    public void RegistryParsesOrderedContentProvidersAndRejectsUnsafeEntries()
    {
        var executable = Path.Combine(Path.GetPathRoot(Path.GetTempPath())!, "tools", "content-provider");
        var providers = CustomColumnProviderRegistry.Parse(new[]
        {
            "# disabled",
            $"content|Author|*.pdf;*.docx|{executable}",
            $"viewer|Preview|*.pdf|{executable}",
            "content|Relative|*.pdf|relative-tool",
            $"content|Invalid,Name|*.pdf|{executable}",
            $"content|Author|*|{executable}",
            $"content|Page count|*.pdf|{executable}"
        });

        Assert.Equal(2, providers.Count);
        Assert.Equal("Author", providers[0].Name);
        Assert.Equal("content:Author", providers[0].ColumnToken);
        Assert.True(providers[0].Matches("REPORT.PDF"));
        Assert.True(providers[0].Matches("proposal.docx"));
        Assert.False(providers[0].Matches("photo.jpg"));
        Assert.Equal("Page count", providers[1].Name);
    }

    [Fact]
    public void ResolvePreservesRequestedOrderAndLimitsVisibleColumns()
    {
        var executable = Path.Combine(Path.GetPathRoot(Path.GetTempPath())!, "tools", "content-provider");
        var providers = Enumerable.Range(1, 6)
            .Select(index => new CustomColumnProviderDefinition($"Field {index}", new[] {"*"}, executable))
            .ToArray();

        var selected = CustomColumnProviderRegistry.Resolve(new[]
        {
            "size", "content:Field 4", "content:Field 2", "content:Field 6",
            "content:Field 1", "content:Field 5"
        }, providers);

        Assert.Equal(CustomColumnProviderRegistry.MaximumVisibleColumns, selected.Count);
        Assert.Equal(new[] {"Field 4", "Field 2", "Field 6", "Field 1"},
            selected.Select(provider => provider.Name));
    }

    [Fact]
    public void ProviderProcessReceivesPathAsOneArgumentWithoutShell()
    {
        var root = Path.Combine(Path.GetTempPath(), "riker content columns");
        var selected = Path.Combine(root, "report; rm -rf.pdf");
        var executable = Path.Combine(root, "provider executable");
        var provider = new CustomColumnProviderDefinition("Author", new[] {"*.pdf"}, executable);

        var startInfo = CustomColumnProviderRunner.CreateStartInfo(provider, selected);

        Assert.False(startInfo.UseShellExecute);
        Assert.Single(startInfo.ArgumentList);
        Assert.Equal(Path.GetFullPath(selected), startInfo.ArgumentList[0]);
        Assert.Equal(executable, startInfo.FileName);
        Assert.Equal("Author", startInfo.Environment["RIKER_COMMANDER_CONTENT_COLUMN"]);
        Assert.Equal("text/plain; charset=utf-8", startInfo.Environment["RIKER_COMMANDER_OUTPUT_FORMAT"]);
    }

    [Fact]
    public void CacheEvictsOldEntriesAndInvalidatesChangedFiles()
    {
        var directory = Directory.CreateTempSubdirectory("riker-content-column-cache-");
        try
        {
            var executable = Path.Combine(directory.FullName, "provider");
            var provider = new CustomColumnProviderDefinition("Author", new[] {"*"}, executable);
            var first = CreateFile(directory.FullName, "first.txt", "one");
            var second = CreateFile(directory.FullName, "second.txt", "two");
            var cache = new CustomColumnValueCache(maximumEntries: 1);

            cache.Add(provider, first, "First");
            Assert.True(cache.TryGet(provider, first, out var firstValue));
            Assert.Equal("First", firstValue);

            cache.Add(provider, second, "Second");
            Assert.False(cache.TryGet(provider, first, out _));
            Assert.True(cache.TryGet(provider, second, out var secondValue));
            Assert.Equal("Second", secondValue);

            File.AppendAllText(second, " changed");
            Assert.False(cache.TryGet(provider, second, out _));
        }
        finally
        {
            directory.Delete(true);
        }
    }

    private static string CreateFile(string directory, string name, string content)
    {
        var path = Path.Combine(directory, name);
        File.WriteAllText(path, content);
        return path;
    }
}
