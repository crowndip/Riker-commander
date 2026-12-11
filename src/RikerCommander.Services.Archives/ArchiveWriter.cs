using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using RikerCommander.Services.Abstractions;
using RikerCommander.Services.Abstractions.Archive;
using SharpCompress.Common;
using SharpCompress.Writers;

namespace RikerCommander.Services.Archives;

public class ArchiveWriter : IArchiveWriter
{
    private readonly IFileService _fileService;
    private readonly IPathService _pathService;
    private readonly IDirectoryService _directoryService;
    private readonly ArchiveType _archiveType;
    private readonly WriterOptions _options;

    public ArchiveWriter(
        IFileService fileService,
        IPathService pathService,
        IDirectoryService directoryService,
        ArchiveType archiveType,
        WriterOptions options)
    {
        _fileService = fileService;
        _pathService = pathService;
        _directoryService = directoryService;
        _archiveType = archiveType;
        _options = options;
    }

    public async Task PackAsync(
        IReadOnlyList<string> files,
        IReadOnlyList<string> directories,
        string sourceDirectory,
        string outputFile,
        CancellationToken cancellationToken = default,
        IProgress<double> progress = null)
    {
        cancellationToken.ThrowIfCancellationRequested();
        progress?.Report(0);

        var sourceRoot = Path.GetFullPath(sourceDirectory);
        var outputPath = Path.GetFullPath(outputFile);
        var entries = BuildEntryPlan(files, directories, sourceRoot, outputPath, cancellationToken);
        var temporaryPath = CreateTemporaryPath(outputPath);

        try
        {
            await using (var outStream = _fileService.OpenWrite(temporaryPath))
            {
                using var writer = WriterFactory.OpenWriter(outStream, _archiveType, _options);

                for (var index = 0; index < entries.Count; index++)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    var entry = entries[index];
                    writer.Write(entry.ArchivePath, entry.SourcePath);
                    cancellationToken.ThrowIfCancellationRequested();

                    // Reserve the final one percent for finalizing the archive and
                    // atomically replacing the destination.
                    if (entries.Count > 0)
                    {
                        progress?.Report((double) (index + 1) / entries.Count * 0.99);
                    }
                }
            }

            cancellationToken.ThrowIfCancellationRequested();
            File.Move(temporaryPath, outputPath, true);
            progress?.Report(1);
        }
        catch
        {
            TryDeleteTemporaryFile(temporaryPath);
            throw;
        }
    }

    private IReadOnlyList<ArchiveEntryPlan> BuildEntryPlan(
        IEnumerable<string> files,
        IEnumerable<string> directories,
        string sourceRoot,
        string outputPath,
        CancellationToken cancellationToken)
    {
        var pathComparer = OperatingSystem.IsWindows()
            ? StringComparer.OrdinalIgnoreCase
            : StringComparer.Ordinal;
        var plannedArchivePaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var sourcePaths = files
            .Concat(directories.SelectMany(directory => _directoryService.GetFilesRecursively(directory)))
            .Select(Path.GetFullPath)
            .Where(path => !pathComparer.Equals(path, outputPath))
            .Distinct(pathComparer)
            .ToArray();
        var result = new List<ArchiveEntryPlan>(sourcePaths.Length);

        foreach (var sourcePath in sourcePaths)
        {
            cancellationToken.ThrowIfCancellationRequested();
            ValidateSource(sourceRoot, sourcePath);

            var archivePath = _pathService
                .GetRelativePath(sourceRoot, sourcePath)
                .Replace('\\', '/');
            if (!plannedArchivePaths.Add(archivePath))
            {
                throw new InvalidDataException(
                    $"Multiple source files map to the archive entry '{archivePath}'.");
            }

            result.Add(new ArchiveEntryPlan(sourcePath, archivePath));
        }

        return result;
    }

    private static void ValidateSource(string sourceRoot, string sourcePath)
    {
        if (!File.Exists(sourcePath))
        {
            throw new FileNotFoundException("Archive source file was not found.", sourcePath);
        }

        var comparison = OperatingSystem.IsWindows()
            ? StringComparison.OrdinalIgnoreCase
            : StringComparison.Ordinal;
        var rootWithSeparator = sourceRoot.TrimEnd(
            Path.DirectorySeparatorChar,
            Path.AltDirectorySeparatorChar) + Path.DirectorySeparatorChar;
        if (!sourcePath.StartsWith(rootWithSeparator, comparison))
        {
            throw new InvalidDataException(
                $"Archive source '{sourcePath}' is outside source directory '{sourceRoot}'.");
        }

        if ((File.GetAttributes(sourcePath) & FileAttributes.ReparsePoint) != 0)
        {
            throw new InvalidDataException(
                $"Archive source links and reparse points are not supported: '{sourcePath}'.");
        }
    }

    private static string CreateTemporaryPath(string outputPath)
    {
        string temporaryPath;
        do
        {
            temporaryPath = $"{outputPath}.rikercommander-pack-{Guid.NewGuid():N}.tmp";
        }
        while (File.Exists(temporaryPath) || Directory.Exists(temporaryPath));

        return temporaryPath;
    }

    private static void TryDeleteTemporaryFile(string temporaryPath)
    {
        try
        {
            if (File.Exists(temporaryPath))
            {
                File.SetAttributes(temporaryPath, FileAttributes.Normal);
                File.Delete(temporaryPath);
            }
        }
        catch
        {
            // Best-effort cleanup only. The original destination is never removed.
        }
    }

    private sealed class ArchiveEntryPlan
    {
        public string SourcePath { get; }

        public string ArchivePath { get; }

        public ArchiveEntryPlan(string sourcePath, string archivePath)
        {
            SourcePath = sourcePath;
            ArchivePath = archivePath;
        }
    }
}
