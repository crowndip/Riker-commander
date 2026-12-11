using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using RikerCommander.Services.Abstractions;
using RikerCommander.Services.Abstractions.Models.Checksums;
using Moq;
using Xunit;

namespace RikerCommander.Services.Tests;

public sealed class ChecksumServiceTests : IDisposable
{
    private readonly string _directory;
    private readonly IChecksumService _service;

    public ChecksumServiceTests()
    {
        _directory = Path.Combine(Path.GetTempPath(), $"rikercommander-checksum-tests-{Guid.NewGuid():N}");
        Directory.CreateDirectory(_directory);
        var fileService = new Mock<IFileService>();
        fileService
            .Setup(service => service.OpenRead(It.IsAny<string>()))
            .Returns<string>(File.OpenRead);
        _service = new ChecksumService(fileService.Object);
    }

    [Theory]
    [InlineData(ChecksumAlgorithm.Crc32, "352441c2")]
    [InlineData(ChecksumAlgorithm.Md5, "900150983cd24fb0d6963f7d28e17f72")]
    [InlineData(ChecksumAlgorithm.Sha1, "a9993e364706816aba3e25717850c26c9cd0d89d")]
    [InlineData(ChecksumAlgorithm.Sha256,
        "ba7816bf8f01cfea414140de5dae2223b00361a396177a9cb410ff61f20015ad")]
    [InlineData(ChecksumAlgorithm.Sha512,
        "ddaf35a193617abacc417349ae20413112e6fa4e89a97ea20a9eeee64b55d39a" +
        "2192992a274fc1a836ba3c23a3feebbd454d4423643ce80e2a9ac94fa54ca49f")]
    public async Task ComputeHashAsyncReturnsKnownHash(
        ChecksumAlgorithm algorithm,
        string expected)
    {
        var filePath = Path.Combine(_directory, "abc.txt");
        await File.WriteAllTextAsync(filePath, "abc");

        var actual = await _service.ComputeHashAsync(filePath, algorithm);

        Assert.Equal(expected, actual);
    }

    [Theory]
    [InlineData(ChecksumAlgorithm.Crc32, "checksums.sfv")]
    [InlineData(ChecksumAlgorithm.Md5, "checksums.md5")]
    [InlineData(ChecksumAlgorithm.Sha1, "checksums.sha1")]
    [InlineData(ChecksumAlgorithm.Sha256, "checksums.sha256")]
    [InlineData(ChecksumAlgorithm.Sha512, "checksums.sha512")]
    public async Task CreateAndVerifyManifestSupportsAllAlgorithms(
        ChecksumAlgorithm algorithm,
        string manifestName)
    {
        var file = Path.Combine(_directory, "file with spaces.txt");
        var manifest = Path.Combine(_directory, manifestName);
        await File.WriteAllTextAsync(file, "abc");

        await _service.CreateManifestAsync(new[] {file}, manifest, algorithm);
        var verification = await _service.VerifyManifestAsync(manifest);

        var result = Assert.Single(verification);
        Assert.Equal(ChecksumVerificationStatus.Verified, result.Status);
        Assert.Equal("file with spaces.txt", result.RelativePath);
    }

    [Fact]
    public async Task ComputeHashAsyncReportsByteProgress()
    {
        var filePath = Path.Combine(_directory, "progress.bin");
        await File.WriteAllBytesAsync(filePath, new byte[256 * 1024]);
        var reported = new List<ChecksumProgress>();

        await _service.ComputeHashAsync(
            filePath,
            ChecksumAlgorithm.Sha256,
            default,
            new ImmediateProgress<ChecksumProgress>(reported.Add));

        Assert.NotEmpty(reported);
        Assert.Equal(0, reported[0].Fraction);
        Assert.Equal(1, reported[^1].Fraction);
        Assert.Contains(reported, progress => progress.Fraction > 0 && progress.Fraction < 1);
        Assert.All(reported, progress => Assert.Equal(filePath, progress.FilePath));
    }

    [Fact]
    public async Task CreateAndVerifyManifestSupportsSpacesAndMultipleFiles()
    {
        var first = Path.Combine(_directory, "first file.txt");
        var second = Path.Combine(_directory, "second.txt");
        var manifest = Path.Combine(_directory, "checksums.sha256");
        await File.WriteAllTextAsync(first, "first");
        await File.WriteAllTextAsync(second, "second");

        var created = await _service.CreateManifestAsync(
            new[] {second, first, first},
            manifest,
            ChecksumAlgorithm.Sha256);
        var verification = await _service.VerifyManifestAsync(manifest);

        Assert.Equal(2, created.EntriesWritten);
        Assert.Equal(Path.GetFullPath(manifest), created.ManifestPath);
        Assert.Equal(2, verification.Count);
        Assert.All(verification, result =>
            Assert.Equal(ChecksumVerificationStatus.Verified, result.Status));
        var text = await File.ReadAllTextAsync(manifest);
        Assert.Contains(" *first file.txt", text);
    }

    [Fact]
    public async Task VerifyManifestReportsMismatchAndMissingFiles()
    {
        var changed = Path.Combine(_directory, "changed.txt");
        var missing = Path.Combine(_directory, "missing.txt");
        var manifest = Path.Combine(_directory, "checksums.sha256");
        await File.WriteAllTextAsync(changed, "original");
        await File.WriteAllTextAsync(missing, "remove me");
        await _service.CreateManifestAsync(
            new[] {changed, missing},
            manifest,
            ChecksumAlgorithm.Sha256);
        await File.WriteAllTextAsync(changed, "modified");
        File.Delete(missing);

        var verification = await _service.VerifyManifestAsync(manifest);

        Assert.Contains(verification, result =>
            result.RelativePath == "changed.txt"
            && result.Status == ChecksumVerificationStatus.Mismatch);
        Assert.Contains(verification, result =>
            result.RelativePath == "missing.txt"
            && result.Status == ChecksumVerificationStatus.Missing);
    }

    [Fact]
    public async Task VerifyManifestRejectsTraversal()
    {
        var manifest = Path.Combine(_directory, "unsafe.sha256");
        await File.WriteAllTextAsync(
            manifest,
            $"{new string('0', 64)} *../outside.txt{System.Environment.NewLine}");

        await Assert.ThrowsAsync<InvalidDataException>(() =>
            _service.VerifyManifestAsync(manifest));
    }

    [Fact]
    public async Task VerifyManifestRejectsDuplicateEntries()
    {
        var manifest = Path.Combine(_directory, "duplicate.sha256");
        var hash = new string('0', 64);
        await File.WriteAllLinesAsync(manifest, new[]
        {
            $"{hash} *file.txt",
            $"{hash} *file.txt"
        });

        await Assert.ThrowsAsync<InvalidDataException>(() =>
            _service.VerifyManifestAsync(manifest));
    }

    [Fact]
    public async Task CancelledManifestCreationCleansTemporaryFile()
    {
        var file = Path.Combine(_directory, "file.txt");
        var manifest = Path.Combine(_directory, "cancelled.sha256");
        await File.WriteAllTextAsync(file, "content");
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();

        await Assert.ThrowsAsync<OperationCanceledException>(() =>
            _service.CreateManifestAsync(
                new[] {file},
                manifest,
                ChecksumAlgorithm.Sha256,
                cancellation.Token));

        Assert.False(File.Exists(manifest));
        Assert.Empty(Directory.EnumerateFiles(_directory, "*.rikercommander-checksum-*.tmp"));
    }

    public void Dispose()
    {
        if (Directory.Exists(_directory))
        {
            Directory.Delete(_directory, true);
        }
    }

    private sealed class ImmediateProgress<T> : IProgress<T>
    {
        private readonly Action<T> _callback;

        public ImmediateProgress(Action<T> callback)
        {
            _callback = callback;
        }

        public void Report(T value) => _callback(value);
    }
}
