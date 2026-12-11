using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using RikerCommander.Services.Abstractions;
using RikerCommander.Services.Abstractions.Archive;
using RikerCommander.Services.Abstractions.Models.Archive;
using RikerCommander.Services.Archives.Interfaces;

namespace RikerCommander.Services.Archives;

public class SingleFileZipArchiveReader : IArchiveReader
{
    private readonly IFileService _fileService;
    private readonly IFileNameGenerationService _fileNameGenerationService;
    private readonly IPathService _pathService;
    private readonly IStreamFactory _streamFactory;
    private readonly ArchiveExtractionLimits _limits;

    public SingleFileZipArchiveReader(
        IFileService fileService,
        IFileNameGenerationService fileNameGenerationService,
        IPathService pathService,
        IStreamFactory streamFactory,
        ArchiveExtractionLimits limits = null)
    {
        _fileService = fileService;
        _fileNameGenerationService = fileNameGenerationService;
        _pathService = pathService;
        _streamFactory = streamFactory;
        _limits = limits ?? new ArchiveExtractionLimits();
        _limits.Validate();
    }

    public Task<IReadOnlyList<ArchiveEntryInfo>> ListEntriesAsync(
        string archivePath,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        IReadOnlyList<ArchiveEntryInfo> entries = new[]
        {
            new ArchiveEntryInfo(_pathService.GetFileNameWithoutExtension(archivePath), false, 0, 0)
        };
        return Task.FromResult(entries);
    }

    public Task ExtractAsync(
        string archivePath,
        string outputDirectory,
        CancellationToken cancellationToken = default,
        IProgress<double> progress = null) =>
        ExtractCoreAsync(archivePath, outputDirectory, null, cancellationToken, progress);

    public Task ExtractSelectedAsync(
        string archivePath,
        string outputDirectory,
        IReadOnlyCollection<string> selectedEntries,
        CancellationToken cancellationToken = default,
        IProgress<double> progress = null)
    {
        if (selectedEntries is null)
        {
            throw new ArgumentNullException(nameof(selectedEntries));
        }

        return ExtractCoreAsync(archivePath, outputDirectory, selectedEntries, cancellationToken, progress);
    }

    public async Task<ArchiveTestResult> TestAsync(
        string archivePath,
        CancellationToken cancellationToken = default,
        IProgress<double> progress = null)
    {
        cancellationToken.ThrowIfCancellationRequested();
        progress?.Report(0);
        await using var inputStream = _fileService.OpenRead(archivePath);
        await using var zipStream = _streamFactory.Create(inputStream);
        var totalBytes = 0L;
        var lastReportedProgress = 0d;
        using var quotaStream = new ExtractionQuotaStream(
            Stream.Null,
            _limits.MaxEntryBytes,
            () => totalBytes,
            bytes =>
            {
                totalBytes += bytes;
                lastReportedProgress = ReportProgress(inputStream, progress, lastReportedProgress);
            },
            _limits.MaxTotalBytes,
            cancellationToken);
        await zipStream.CopyToAsync(quotaStream, 81920, cancellationToken);
        progress?.Report(1);
        return new ArchiveTestResult(1, 1, totalBytes);
    }

    private async Task ExtractCoreAsync(
        string archivePath,
        string outputDirectory,
        IReadOnlyCollection<string> selectedEntries,
        CancellationToken cancellationToken,
        IProgress<double> progress)
    {
        cancellationToken.ThrowIfCancellationRequested();
        progress?.Report(0);

        var entryKey = _pathService.GetFileNameWithoutExtension(archivePath);
        if (selectedEntries is not null)
        {
            if (selectedEntries.Any(string.IsNullOrWhiteSpace))
            {
                throw new ArgumentException("Selected archive entry names cannot be empty.", nameof(selectedEntries));
            }

            if (selectedEntries.Count == 0)
            {
                progress?.Report(1);
                return;
            }

            if (selectedEntries.Count != 1 || !selectedEntries.Contains(entryKey, StringComparer.Ordinal))
            {
                throw new InvalidDataException($"The selected archive entry was not found: {string.Join(", ", selectedEntries)}");
            }
        }

        await using var inputStream = _fileService.OpenRead(archivePath);
        await using var zipStream = _streamFactory.Create(inputStream);

        var outputFilePath = GetOutputFilePath(archivePath, outputDirectory);
        var temporaryPath = $"{outputFilePath}.rikercommander-extract-{Guid.NewGuid():N}.tmp";
        var totalBytes = 0L;
        var lastReportedProgress = 0d;

        try
        {
            await using (var outputStream = _fileService.OpenWrite(temporaryPath))
            using (var quotaStream = new ExtractionQuotaStream(
                outputStream,
                _limits.MaxEntryBytes,
                () => totalBytes,
                bytes =>
                {
                    totalBytes += bytes;
                    lastReportedProgress = ReportProgress(inputStream, progress, lastReportedProgress);
                },
                _limits.MaxTotalBytes,
                cancellationToken))
            {
                await zipStream.CopyToAsync(quotaStream, 81920, cancellationToken);
                await quotaStream.FlushAsync(cancellationToken);
            }

            cancellationToken.ThrowIfCancellationRequested();
            var finalFileName = _pathService.GetFileName(outputFilePath);
            if (!_fileService.Rename(temporaryPath, finalFileName))
            {
                throw new IOException($"Failed to commit extracted file '{outputFilePath}'.");
            }

            progress?.Report(1);
        }
        catch
        {
            _fileService.Remove(temporaryPath);
            throw;
        }
    }

    private static double ReportProgress(
        Stream inputStream,
        IProgress<double> progress,
        double lastReportedProgress)
    {
        if (progress is null || !inputStream.CanSeek || inputStream.Length <= 0)
        {
            return lastReportedProgress;
        }

        var currentProgress = Math.Min(0.99, (double) inputStream.Position / inputStream.Length * 0.99);
        if (currentProgress > lastReportedProgress)
        {
            progress.Report(currentProgress);

            return currentProgress;
        }

        return lastReportedProgress;
    }

    private string GetOutputFilePath(string archivePath, string outputDirectory)
    {
        var archiveFileName = _pathService.GetFileNameWithoutExtension(archivePath);
        var outputFilePath = _pathService.Combine(outputDirectory, archiveFileName);

        return _fileNameGenerationService.GenerateFullName(outputFilePath);
    }
}