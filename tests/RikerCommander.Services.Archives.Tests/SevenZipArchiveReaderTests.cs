using System;
using System.IO;
using System.Threading.Tasks;
using Moq;
using RikerCommander.Services.Abstractions;
using RikerCommander.Services.Abstractions.Archive;
using Xunit;

namespace RikerCommander.Services.Archives.Tests;

public class SevenZipArchiveReaderTests
{
    private const string Fixture = "N3q8ryccAATjJSEqgwAAAAAAAAAhAAAAAAAAABCl+xQBABZhcmNoaXZlIGJyb3dzZXIgZml4dHVyZQAAAIEzB64Pz7XvEA/r6py/Nj3+dICx5CP/OyrDakBNiVTWS/k3LjE0hWDmqTHvOkR+tPHdDlhWWFiqFJoThzlMzWdq12rB4zo7gSMKxb/EE0goQ04eFoP6OFyQNqBUNTTd+IwlBy12zhcGGwEJaAAHCwEAASMDAQEFXQAQAAAMgIYKAZbmQeYAAA==";

    [Theory]
    [InlineData("sample.7z")]
    [InlineData("sample.7Z")]
    public async Task ListsTestsAndExtractsRealSevenZipArchive(string archivePath)
    {
        var reader = CreateReader(archivePath);
        var entries = await reader.ListEntriesAsync(archivePath);
        var file = Assert.Single(entries, entry => !entry.IsDirectory);
        Assert.Equal("folder/child.txt", file.Key);
        Assert.Equal(23, file.Size);
        Assert.Contains(entries, entry => entry.IsDirectory && entry.Key.TrimEnd('/') == "folder");
        var result = await reader.TestAsync(archivePath);
        Assert.Equal(1, result.FileCount);

        var destination = Directory.CreateTempSubdirectory("riker-7z-reader-");
        var filePath = Path.Combine(destination.FullName, "folder", "child.txt");
        try
        {
            await reader.ExtractSelectedAsync(archivePath, destination.FullName, new[] {file.Key});
            Assert.Equal("archive browser fixture", await File.ReadAllTextAsync(filePath));
            Assert.Equal(new[] {filePath}, Directory.GetFiles(destination.FullName, "*", SearchOption.AllDirectories));
        }
        finally
        {
            File.Delete(filePath);
            var folder = Path.Combine(destination.FullName, "folder");
            if (Directory.Exists(folder))
            {
                Directory.Delete(folder);
            }
            destination.Delete();
        }
    }

    [Fact]
    public async Task SevenZipExtractionStillHonorsSizeLimits()
    {
        var reader = CreateReader("sample.7z", new ArchiveExtractionLimits {MaxEntryBytes = 10});
        var destination = Directory.CreateTempSubdirectory("riker-7z-quota-");
        try
        {
            await Assert.ThrowsAsync<InvalidDataException>(() => reader.ExtractAsync("sample.7z", destination.FullName));
            Assert.Empty(Directory.GetFiles(destination.FullName, "*", SearchOption.AllDirectories));
        }
        finally
        {
            var folder = Path.Combine(destination.FullName, "folder");
            if (Directory.Exists(folder))
            {
                Directory.Delete(folder);
            }
            destination.Delete();
        }
    }

    private static ArchiveReader CreateReader(string archivePath, ArchiveExtractionLimits limits = null)
    {
        var files = new Mock<IFileService>();
        files.Setup(files => files.OpenRead(archivePath))
            .Returns(() => new MemoryStream(Convert.FromBase64String(Fixture)));
        return new ArchiveReader(files.Object, limits);
    }
}
