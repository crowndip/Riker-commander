using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using RikerCommander.Services.Abstractions;
using RikerCommander.Services.Abstractions.Archive;
using RikerCommander.Services.Abstractions.Models.Archive;
using SharpCompress.Readers;
using SharpCompress.Archives.SevenZip;

namespace RikerCommander.Services.Archives;

public class ArchiveReader : IArchiveReader
{
    private readonly IFileService _fileService;
    private readonly ArchiveExtractionLimits _limits;
    private readonly string _password;

    public ArchiveReader(
        IFileService fileService,
        ArchiveExtractionLimits limits = null,
        string password = null)
    {
        _fileService = fileService;
        _limits = limits ?? new ArchiveExtractionLimits();
        _limits.Validate();
        _password = string.IsNullOrEmpty(password) ? null : password;
    }

    public Task<IReadOnlyList<ArchiveEntryInfo>> ListEntriesAsync(
        string archivePath,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var entries = new List<ArchiveEntryInfo>();
        using var inStream = _fileService.OpenRead(archivePath);
        var readerOptions = CreateReaderOptions();
        using var sevenZipArchive = OpenSevenZipArchive(archivePath, inStream, readerOptions);
        using var reader = sevenZipArchive?.ExtractAllEntries() ?? ReaderFactory.OpenReader(inStream, readerOptions);

        while (reader.MoveToNextEntry())
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (entries.Count >= _limits.MaxEntries)
            {
                throw new InvalidDataException(
                    $"Archive contains more than the configured {_limits.MaxEntries} entries.");
            }

            var entry = reader.Entry;
            ValidateEntry(entry.Key, entry.LinkTarget);
            entries.Add(new ArchiveEntryInfo(
                entry.Key,
                entry.IsDirectory,
                Math.Max(0, entry.Size),
                Math.Max(0, entry.CompressedSize)));
        }

        return Task.FromResult<IReadOnlyList<ArchiveEntryInfo>>(entries);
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

    public Task<ArchiveTestResult> TestAsync(
        string archivePath,
        CancellationToken cancellationToken = default,
        IProgress<double> progress = null)
    {
        cancellationToken.ThrowIfCancellationRequested();
        progress?.Report(0);

        using var inStream = _fileService.OpenRead(archivePath);
        var readerOptions = CreateReaderOptions();
        using var sevenZipArchive = OpenSevenZipArchive(archivePath, inStream, readerOptions);
        using var reader = sevenZipArchive?.ExtractAllEntries() ?? ReaderFactory.OpenReader(inStream, readerOptions);
        var entryCount = 0;
        var fileCount = 0;
        var totalBytes = 0L;
        var lastReportedProgress = 0d;

        while (reader.MoveToNextEntry())
        {
            cancellationToken.ThrowIfCancellationRequested();
            entryCount++;
            if (entryCount > _limits.MaxEntries)
            {
                throw new InvalidDataException(
                    $"Archive contains more than the configured {_limits.MaxEntries} entries.");
            }

            var entry = reader.Entry;
            ValidateEntry(entry.Key, entry.LinkTarget);
            if (entry.IsDirectory)
            {
                continue;
            }

            ValidateEntrySize(entry.Key, entry.Size, totalBytes);
            fileCount++;
            using var quotaStream = new ExtractionQuotaStream(
                Stream.Null,
                _limits.MaxEntryBytes,
                () => totalBytes,
                bytes =>
                {
                    totalBytes += bytes;
                    lastReportedProgress = ReportProgress(inStream, progress, lastReportedProgress);
                },
                _limits.MaxTotalBytes,
                cancellationToken);
            reader.WriteEntryTo(quotaStream);
        }

        progress?.Report(1);
        return Task.FromResult(new ArchiveTestResult(entryCount, fileCount, totalBytes));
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

        var selected = selectedEntries is null
            ? null
            : new HashSet<string>(selectedEntries, StringComparer.Ordinal);
        if (selected?.Any(string.IsNullOrWhiteSpace) == true)
        {
            throw new ArgumentException("Selected archive entry names cannot be empty.", nameof(selectedEntries));
        }
        var foundSelected = selected is null
            ? null
            : new HashSet<string>(StringComparer.Ordinal);

        var extractionRoot = Path.GetFullPath(outputDirectory);
        Directory.CreateDirectory(extractionRoot);
        RejectReparsePoint(extractionRoot);

        var createdFiles = new List<string>();
        var createdDirectories = new List<string>();
        var totalBytes = 0L;
        var entryCount = 0;

        try
        {
            await using var inStream = _fileService.OpenRead(archivePath);
            var readerOptions = CreateReaderOptions();
            using var sevenZipArchive = OpenSevenZipArchive(archivePath, inStream, readerOptions);
            using var reader = sevenZipArchive?.ExtractAllEntries() ?? ReaderFactory.OpenReader(inStream, readerOptions);
            var lastReportedProgress = 0d;

            void ReportProgress()
            {
                if (progress is null || !inStream.CanSeek || inStream.Length <= 0)
                {
                    return;
                }

                // Reserve the final one percent for committing the last staged
                // entry and completing rollback bookkeeping.
                var currentProgress = Math.Min(0.99, (double) inStream.Position / inStream.Length * 0.99);
                if (currentProgress > lastReportedProgress)
                {
                    lastReportedProgress = currentProgress;
                    progress.Report(currentProgress);
                }
            }

            while (reader.MoveToNextEntry())
            {
                cancellationToken.ThrowIfCancellationRequested();
                entryCount++;
                if (entryCount > _limits.MaxEntries)
                {
                    throw new InvalidDataException(
                        $"Archive contains more than the configured {_limits.MaxEntries} entries.");
                }

                var entry = reader.Entry;
                ValidateEntry(entry.Key, entry.LinkTarget);

                var destination = GetContainedDestination(extractionRoot, entry.Key);
                if (selected is not null && !selected.Contains(entry.Key))
                {
                    continue;
                }

                foundSelected?.Add(entry.Key);
                if (entry.IsDirectory)
                {
                    EnsureDirectory(extractionRoot, destination, createdDirectories);
                    continue;
                }

                ValidateEntrySize(entry.Key, entry.Size, totalBytes);

                var parentDirectory = Path.GetDirectoryName(destination)
                    ?? throw new InvalidDataException($"Archive entry '{entry.Key}' has no parent directory.");
                EnsureDirectory(extractionRoot, parentDirectory, createdDirectories);
                RejectExistingDestination(destination, entry.Key);

                var temporaryPath = CreateTemporaryPath(destination);
                try
                {
                    await using (var outputStream = new FileStream(
                        temporaryPath,
                        FileMode.CreateNew,
                        FileAccess.Write,
                        FileShare.None,
                        81920,
                        FileOptions.SequentialScan))
                    using (var quotaStream = new ExtractionQuotaStream(
                        outputStream,
                        _limits.MaxEntryBytes,
                        () => totalBytes,
                        bytes =>
                        {
                            totalBytes += bytes;
                            ReportProgress();
                        },
                        _limits.MaxTotalBytes,
                        cancellationToken))
                    {
                        reader.WriteEntryTo(quotaStream);
                        quotaStream.Flush();
                        outputStream.Flush(true);
                    }

                    cancellationToken.ThrowIfCancellationRequested();
                    RejectExistingDestination(destination, entry.Key);
                    File.Move(temporaryPath, destination);
                    createdFiles.Add(destination);
                    ReportProgress();
                }
                catch
                {
                    TryDeleteFile(temporaryPath);
                    throw;
                }
            }

            if (selected is not null && foundSelected.Count != selected.Count)
            {
                var missing = selected.Except(foundSelected, StringComparer.Ordinal).Take(5);
                throw new InvalidDataException(
                    $"The selected archive entries were not found: {string.Join(", ", missing)}");
            }

            progress?.Report(1);
        }
        catch
        {
            RollBack(createdFiles, createdDirectories);
            throw;
        }
    }

    private ReaderOptions CreateReaderOptions() =>
        new() {Password = _password};

    private static SharpCompress.Archives.IArchive OpenSevenZipArchive(
        string archivePath, Stream stream, ReaderOptions readerOptions) =>
        Path.GetExtension(archivePath).Equals(".7z", StringComparison.OrdinalIgnoreCase)
            ? SevenZipArchive.OpenArchive(stream, readerOptions)
            : null;

    private void ValidateEntrySize(string entryKey, long entrySize, long totalBytes)
    {
        if (entrySize > _limits.MaxEntryBytes)
        {
            throw new InvalidDataException(
                $"Archive entry '{entryKey}' exceeds the configured {_limits.MaxEntryBytes} byte limit.");
        }

        if (entrySize >= 0 && totalBytes > _limits.MaxTotalBytes - entrySize)
        {
            throw new InvalidDataException(
                $"Archive exceeds the configured {_limits.MaxTotalBytes} byte total extraction limit.");
        }
    }

    private static void ValidateEntry(string entryKey, string linkTarget)
    {
        if (!string.IsNullOrWhiteSpace(linkTarget))
        {
            throw new InvalidDataException($"Archive link entry '{entryKey}' is not allowed.");
        }

        GetContainedDestination(Path.GetFullPath(Path.GetTempPath()), entryKey);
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

    private static string GetContainedDestination(string extractionRoot, string entryKey)
    {
        if (string.IsNullOrWhiteSpace(entryKey))
        {
            throw new InvalidDataException("Archive contains an entry with an empty path.");
        }

        var normalizedKey = entryKey
            .Replace(Path.AltDirectorySeparatorChar, Path.DirectorySeparatorChar)
            .Replace('/', Path.DirectorySeparatorChar)
            .Replace('\\', Path.DirectorySeparatorChar);

        if (Path.IsPathRooted(normalizedKey))
        {
            throw new InvalidDataException($"Archive entry '{entryKey}' uses an absolute path.");
        }

        var destination = Path.GetFullPath(Path.Combine(extractionRoot, normalizedKey));
        var rootWithSeparator = extractionRoot.TrimEnd(
            Path.DirectorySeparatorChar,
            Path.AltDirectorySeparatorChar) + Path.DirectorySeparatorChar;
        var comparison = OperatingSystem.IsWindows()
            ? StringComparison.OrdinalIgnoreCase
            : StringComparison.Ordinal;

        if (!destination.StartsWith(rootWithSeparator, comparison))
        {
            throw new InvalidDataException(
                $"Archive entry '{entryKey}' escapes the extraction directory.");
        }

        return destination;
    }

    private static void EnsureDirectory(
        string extractionRoot,
        string directory,
        ICollection<string> createdDirectories)
    {
        var relative = Path.GetRelativePath(extractionRoot, directory);
        if (relative == ".")
        {
            RejectReparsePoint(extractionRoot);
            return;
        }

        var current = extractionRoot;
        foreach (var segment in relative.Split(
                     new[] {Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar},
                     StringSplitOptions.RemoveEmptyEntries))
        {
            current = Path.Combine(current, segment);
            if (Directory.Exists(current))
            {
                RejectReparsePoint(current);
                continue;
            }

            if (File.Exists(current))
            {
                throw new InvalidDataException(
                    $"Archive directory '{current}' conflicts with an existing file.");
            }

            Directory.CreateDirectory(current);
            createdDirectories.Add(current);
        }
    }

    private static void RejectExistingDestination(string destination, string entryKey)
    {
        if (File.Exists(destination) || Directory.Exists(destination))
        {
            throw new InvalidDataException(
                $"Archive entry '{entryKey}' would overwrite an existing file or directory.");
        }
    }

    private static void RejectReparsePoint(string path)
    {
        if ((File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0)
        {
            throw new InvalidDataException(
                $"Archive extraction through symbolic links or reparse points is not allowed: '{path}'.");
        }
    }

    private static string CreateTemporaryPath(string destination)
    {
        string temporaryPath;
        do
        {
            temporaryPath = $"{destination}.rikercommander-extract-{Guid.NewGuid():N}.tmp";
        }
        while (File.Exists(temporaryPath) || Directory.Exists(temporaryPath));

        return temporaryPath;
    }

    private static void RollBack(
        IEnumerable<string> createdFiles,
        IEnumerable<string> createdDirectories)
    {
        foreach (var file in createdFiles.Reverse())
        {
            TryDeleteFile(file);
        }

        foreach (var directory in createdDirectories.Reverse())
        {
            try
            {
                if (Directory.Exists(directory) && !Directory.EnumerateFileSystemEntries(directory).Any())
                {
                    Directory.Delete(directory);
                }
            }
            catch
            {
                // Best-effort rollback only. Never remove pre-existing content.
            }
        }
    }

    private static void TryDeleteFile(string file)
    {
        try
        {
            if (File.Exists(file))
            {
                File.SetAttributes(file, FileAttributes.Normal);
                File.Delete(file);
            }
        }
        catch
        {
            // Best-effort cleanup only.
        }
    }
}