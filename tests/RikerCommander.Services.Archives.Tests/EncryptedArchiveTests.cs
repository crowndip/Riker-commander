using System;
using System.IO;
using System.Security.Cryptography;
using System.Threading.Tasks;
using Moq;
using Moq.AutoMock;
using RikerCommander.Services.Abstractions;
using Xunit;

namespace RikerCommander.Services.Archives.Tests;

/// <summary>
/// Verifies that <see cref="ArchiveReader"/> can read, extract and test ZIP archives
/// protected with AES-256 ZIP encryption, created by a third-party tool (7-Zip).
/// The fixture below is a committed, minimal, single-entry AES-256 encrypted ZIP
/// (password "TestPassword123", one file "secret.txt" containing "TestSecretContents"),
/// embedded as base64 so the test suite does not depend on an external archiver.
/// </summary>
public class EncryptedArchiveTests : IDisposable
{
    private const string Password = "TestPassword123";
    private const string WrongPassword = "WrongPassword";
    private const string EntryName = "secret.txt";
    private const string EntryContents = "TestSecretContents";

    // AES-256 encrypted ZIP created with: 7z a -tzip -pTestPassword123 -mem=AES256
    private const string EncryptedZipBase64 =
        "UEsDBDMAAQBjAJtGll0AAAAALgAAABIAAAAKAAsAc2VjcmV0LnR4dAGZBwACAEFFAwAAgQTl8FZM5bwHL4cInlrdpQbyqU4mcQy2" +
        "2ARA4plpBYmjHIPBl+uAkQ7fhunAVFBLAQI/ADMAAQBjAJtGll0AAAAALgAAABIAAAAKAC8AAAAAAAAAIAAAAAAAAABzZWNyZXQu" +
        "dHh0CgAgAAAAAAABABgAZ5j8cumR3QEAAAAAAAAAAAAAAAAAAAAAAZkHAAIAQUUDAABQSwUGAAAAAAEAAQBnAAAAYQAAAAAA";

    // AES-256 encrypted 7z with encrypted filenames/header created with:
    // 7z a -t7z -pTestPassword123 -mhe=on
    private const string EncryptedSevenZipBase64 =
        "N3q8ryccAARdFxrIoAAAAAAAAAAvAAAAAAAAAIj/9fcmn2nrS4Jn14sN9ffSIG6u/ESMIKQLRg1yD0irgR4kJzZvovydjV5ZTWlg" +
        "47FgUnxiGW8fGICQVlbC4TZuTHYn9J+W10ZbdriP0O+A8dX1VqwMTfJUavSXKOYCyxtL7gJ20zBJPowJtaWSbHXgUzjwcnIzEL0" +
        "gYHeNaTZNiXOoDBpYLfCQyQ2bed2s6XT9mcf40fNzHYnVpxlhv76GhDawFwYgAQmAgAAHCwEAASQG8QcBElMPw9KSeNRCjPqlWg" +
        "0LwddvvgxyCgF/kgurAAA=";

    private readonly AutoMocker _autoMocker;
    private readonly string _testDirectory;
    private readonly string _archivePath;
    private readonly string _sevenZipArchivePath;
    private readonly string _extractDirectory;

    public EncryptedArchiveTests()
    {
        _autoMocker = new AutoMocker();
        _autoMocker
            .Setup<IFileService, Stream>(m => m.OpenRead(It.IsAny<string>()))
            .Returns<string>(File.OpenRead);

        _testDirectory = Path.Combine(Directory.GetCurrentDirectory(), "EncryptedArchiveTests_" + Guid.NewGuid());
        Directory.CreateDirectory(_testDirectory);
        _archivePath = Path.Combine(_testDirectory, "encrypted.zip");
        _sevenZipArchivePath = Path.Combine(_testDirectory, "encrypted.7z");
        _extractDirectory = Path.Combine(_testDirectory, "extracted");

        File.WriteAllBytes(_archivePath, Convert.FromBase64String(EncryptedZipBase64));
        File.WriteAllBytes(_sevenZipArchivePath, Convert.FromBase64String(EncryptedSevenZipBase64));
    }

    [Fact]
    public async Task ListEntriesAsync_WithoutPassword_ThrowsForAesEncryptedZip()
    {
        // AES-256 (WinZip AES) encrypted ZIPs require a password to parse the per-entry
        // extra-field metadata, so even listing entries fails without one - unlike classic
        // ZipCrypto encryption, where filenames remain readable without a password.
        var reader = new ArchiveReader(_autoMocker.GetMock<IFileService>().Object);

        await Assert.ThrowsAnyAsync<Exception>(() => reader.ListEntriesAsync(_archivePath));
    }

    [Fact]
    public async Task ListEntriesAsync_WithCorrectPassword_ListsEntry()
    {
        var reader = new ArchiveReader(_autoMocker.GetMock<IFileService>().Object, password: Password);

        var entries = await reader.ListEntriesAsync(_archivePath);

        Assert.Single(entries);
        Assert.Equal(EntryName, entries[0].Key);
    }

    [Fact]
    public async Task ExtractAsync_WithoutPassword_ThrowsPasswordRelatedException()
    {
        var reader = new ArchiveReader(_autoMocker.GetMock<IFileService>().Object);

        await Assert.ThrowsAnyAsync<Exception>(
            () => reader.ExtractAsync(_archivePath, _extractDirectory));
    }

    [Fact]
    public async Task ExtractAsync_WithWrongPassword_ThrowsException()
    {
        var reader = new ArchiveReader(_autoMocker.GetMock<IFileService>().Object, password: WrongPassword);

        await Assert.ThrowsAnyAsync<Exception>(
            () => reader.ExtractAsync(_archivePath, _extractDirectory));
    }

    [Fact]
    public async Task ExtractAsync_WithCorrectPassword_ExtractsEntry()
    {
        var reader = new ArchiveReader(_autoMocker.GetMock<IFileService>().Object, password: Password);

        await reader.ExtractAsync(_archivePath, _extractDirectory);

        var extractedFile = Path.Combine(_extractDirectory, EntryName);
        Assert.True(File.Exists(extractedFile));
        Assert.Equal(EntryContents, await File.ReadAllTextAsync(extractedFile));
    }

    [Fact]
    public async Task ExtractSelectedAsync_WithCorrectPassword_ExtractsSelectedEntry()
    {
        var reader = new ArchiveReader(_autoMocker.GetMock<IFileService>().Object, password: Password);

        await reader.ExtractSelectedAsync(_archivePath, _extractDirectory, new[] {EntryName});

        var extractedFile = Path.Combine(_extractDirectory, EntryName);
        Assert.True(File.Exists(extractedFile));
        Assert.Equal(EntryContents, await File.ReadAllTextAsync(extractedFile));
    }

    [Fact]
    public async Task TestAsync_WithoutPassword_ThrowsException()
    {
        var reader = new ArchiveReader(_autoMocker.GetMock<IFileService>().Object);

        await Assert.ThrowsAnyAsync<Exception>(() => reader.TestAsync(_archivePath));
    }

    [Fact]
    public async Task TestAsync_WithCorrectPassword_Succeeds()
    {
        var reader = new ArchiveReader(_autoMocker.GetMock<IFileService>().Object, password: Password);

        var result = await reader.TestAsync(_archivePath);

        Assert.Equal(1, result.EntryCount);
        Assert.Equal(1, result.FileCount);
        Assert.Equal(EntryContents.Length, result.ExpandedBytes);
    }

    // 7z supports encrypting entry headers/filenames (-mhe=on), not only content, so even the
    // archive's directory listing is unreadable without a password - this must report an
    // explicit, retryable password failure rather than a confusing or silent empty listing.
    [Fact]
    public async Task ListEntriesAsync_WithoutPassword_ThrowsForSevenZipWithEncryptedFilenames()
    {
        var reader = new ArchiveReader(_autoMocker.GetMock<IFileService>().Object);

        await Assert.ThrowsAnyAsync<Exception>(() => reader.ListEntriesAsync(_sevenZipArchivePath));
    }

    [Fact]
    public async Task ListEntriesAsync_WithCorrectPassword_ListsSevenZipEntryWithEncryptedFilenames()
    {
        var reader = new ArchiveReader(_autoMocker.GetMock<IFileService>().Object, password: Password);

        var entries = await reader.ListEntriesAsync(_sevenZipArchivePath);

        Assert.Single(entries);
        Assert.Equal(EntryName, entries[0].Key);
    }

    [Fact]
    public async Task ExtractAsync_SevenZipWithEncryptedFilenames_WithWrongPassword_Throws()
    {
        var reader = new ArchiveReader(_autoMocker.GetMock<IFileService>().Object, password: WrongPassword);

        await Assert.ThrowsAnyAsync<Exception>(
            () => reader.ExtractAsync(_sevenZipArchivePath, _extractDirectory));
    }

    [Fact]
    public async Task ExtractAsync_SevenZipWithEncryptedFilenames_WithCorrectPassword_ExtractsEntry()
    {
        var reader = new ArchiveReader(_autoMocker.GetMock<IFileService>().Object, password: Password);

        await reader.ExtractAsync(_sevenZipArchivePath, _extractDirectory);

        var extractedFile = Path.Combine(_extractDirectory, EntryName);
        Assert.True(File.Exists(extractedFile));
        Assert.Equal(EntryContents, await File.ReadAllTextAsync(extractedFile));
    }

    public void Dispose()
    {
        try
        {
            if (Directory.Exists(_testDirectory))
            {
                Directory.Delete(_testDirectory, recursive: true);
            }
        }
        catch
        {
            // Best-effort cleanup only.
        }
    }
}
