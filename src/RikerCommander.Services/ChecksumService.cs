using System;
using System.Buffers;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using RikerCommander.Services.Abstractions;
using RikerCommander.Services.Abstractions.Models.Checksums;

namespace RikerCommander.Services;

/// <summary>
/// Calculates Total Commander compatible CRC32, MD5 and SHA-1 checksums as
/// well as SHA-2 checksums. It reads/writes SFV and GNU-compatible checksum
/// manifests. Manifest verification is deliberately confined to the manifest
/// directory and rejects symbolic-link traversal.
/// </summary>
public sealed class ChecksumService : IChecksumService
{
    private readonly IFileService _fileService;

    public ChecksumService(IFileService fileService)
    {
        _fileService = fileService;
    }

    public async Task<string> ComputeHashAsync(
        string filePath,
        ChecksumAlgorithm algorithm,
        CancellationToken cancellationToken = default,
        IProgress<ChecksumProgress> progress = null)
    {
        if (string.IsNullOrWhiteSpace(filePath))
        {
            throw new ArgumentException("A file path is required.", nameof(filePath));
        }

        var result = await ComputeHashCoreAsync(
            filePath,
            algorithm,
            cancellationToken,
            (processed, total) => ReportProgress(
                progress,
                filePath,
                0,
                1,
                processed,
                total));
        ReportProgress(progress, filePath, 1, 1, 0, 0);

        return result;
    }

    public async Task<ChecksumManifestResult> CreateManifestAsync(
        IReadOnlyList<string> filePaths,
        string manifestPath,
        ChecksumAlgorithm algorithm,
        CancellationToken cancellationToken = default,
        IProgress<ChecksumProgress> progress = null)
    {
        if (filePaths is null || filePaths.Count == 0)
        {
            throw new ArgumentException("At least one file is required.", nameof(filePaths));
        }

        if (string.IsNullOrWhiteSpace(manifestPath))
        {
            throw new ArgumentException("A manifest path is required.", nameof(manifestPath));
        }

        var fullManifestPath = Path.GetFullPath(manifestPath);
        var manifestDirectory = Path.GetDirectoryName(fullManifestPath)
            ?? throw new InvalidOperationException("The manifest path has no parent directory.");
        Directory.CreateDirectory(manifestDirectory);

        if (File.Exists(fullManifestPath) || Directory.Exists(fullManifestPath))
        {
            throw new IOException($"Manifest '{fullManifestPath}' already exists.");
        }

        var normalizedFiles = filePaths
            .Select(Path.GetFullPath)
            .Distinct(GetPathComparer())
            .OrderBy(path => path, GetPathComparer())
            .ToArray();
        var temporaryPath = $"{fullManifestPath}.rikercommander-checksum-{Guid.NewGuid():N}.tmp";

        try
        {
            await using (var stream = new FileStream(
                temporaryPath,
                FileMode.CreateNew,
                FileAccess.Write,
                FileShare.None,
                81920,
                FileOptions.Asynchronous))
            await using (var writer = new StreamWriter(
                stream,
                new UTF8Encoding(false),
                81920,
                leaveOpen: true))
            {
                for (var index = 0; index < normalizedFiles.Length; index++)
                {
                    var filePath = normalizedFiles[index];
                    cancellationToken.ThrowIfCancellationRequested();
                    EnsureRegularFile(filePath);
                    var relativePath = Path.GetRelativePath(manifestDirectory, filePath);
                    ValidateManifestRelativePath(relativePath);
                    EnsureNoReparsePoints(manifestDirectory, filePath);
                    var hashResult = await ComputeHashCoreAsync(
                        filePath,
                        algorithm,
                        cancellationToken,
                        (processed, total) => ReportProgress(
                            progress,
                            filePath,
                            index,
                            normalizedFiles.Length,
                            processed,
                            total));
                    await writer.WriteLineAsync(FormatManifestLine(
                        hashResult,
                        relativePath,
                        algorithm));
                    ReportProgress(
                        progress,
                        filePath,
                        index + 1,
                        normalizedFiles.Length,
                        0,
                        0);
                }

                await writer.FlushAsync();
                await stream.FlushAsync(cancellationToken);
                stream.Flush(true);
            }

            cancellationToken.ThrowIfCancellationRequested();
            File.Move(temporaryPath, fullManifestPath);
        }
        catch
        {
            TryDelete(temporaryPath);
            throw;
        }

        return new ChecksumManifestResult
        {
            ManifestPath = fullManifestPath,
            EntriesWritten = normalizedFiles.Length
        };
    }

    public async Task<IReadOnlyList<ChecksumVerificationResult>> VerifyManifestAsync(
        string manifestPath,
        CancellationToken cancellationToken = default,
        IProgress<ChecksumProgress> progress = null)
    {
        if (string.IsNullOrWhiteSpace(manifestPath))
        {
            throw new ArgumentException("A manifest path is required.", nameof(manifestPath));
        }

        var fullManifestPath = Path.GetFullPath(manifestPath);
        var manifestDirectory = Path.GetDirectoryName(fullManifestPath)
            ?? throw new InvalidOperationException("The manifest path has no parent directory.");
        EnsureRegularFile(fullManifestPath);

        var entries = new List<ManifestEntry>();
        var paths = new HashSet<string>(GetPathComparer());
        await using (var stream = _fileService.OpenRead(fullManifestPath))
        using (var reader = new StreamReader(stream, Encoding.UTF8, true))
        {
            var lineNumber = 0;
            while (await reader.ReadLineAsync() is { } line)
            {
                cancellationToken.ThrowIfCancellationRequested();
                lineNumber++;
                if (string.IsNullOrWhiteSpace(line))
                {
                    continue;
                }

                if (line.TrimStart().StartsWith(";", StringComparison.Ordinal))
                {
                    continue;
                }

                var entry = ParseManifestLine(line, lineNumber, fullManifestPath);
                ValidateManifestRelativePath(entry.RelativePath);
                var fullPath = GetContainedPath(manifestDirectory, entry.RelativePath);
                if (!paths.Add(fullPath))
                {
                    throw new InvalidDataException(
                        $"Manifest contains duplicate path '{entry.RelativePath}'.");
                }

                entries.Add(entry with {FullPath = fullPath});
            }
        }

        var results = new List<ChecksumVerificationResult>(entries.Count);
        for (var index = 0; index < entries.Count; index++)
        {
            var entry = entries[index];
            cancellationToken.ThrowIfCancellationRequested();
            if (!File.Exists(entry.FullPath))
            {
                results.Add(CreateResult(entry, null, ChecksumVerificationStatus.Missing,
                    "File is missing."));
                ReportProgress(progress, entry.FullPath, index + 1, entries.Count, 0, 0);
                continue;
            }

            try
            {
                EnsureNoReparsePoints(manifestDirectory, entry.FullPath);
                var hashResult = await ComputeHashCoreAsync(
                    entry.FullPath,
                    entry.Algorithm,
                    cancellationToken,
                    (processed, total) => ReportProgress(
                        progress,
                        entry.FullPath,
                        index,
                        entries.Count,
                        processed,
                        total));
                var actualHash = hashResult;
                var status = string.Equals(
                    entry.ExpectedHash,
                    actualHash,
                    StringComparison.OrdinalIgnoreCase)
                    ? ChecksumVerificationStatus.Verified
                    : ChecksumVerificationStatus.Mismatch;
                var message = status == ChecksumVerificationStatus.Verified
                    ? "Checksum verified."
                    : "Checksum does not match.";
                results.Add(CreateResult(entry, actualHash, status, message));
            }
            catch (InvalidDataException exception)
            {
                results.Add(CreateResult(entry, null, ChecksumVerificationStatus.Rejected, exception.Message));
            }

            ReportProgress(progress, entry.FullPath, index + 1, entries.Count, 0, 0);
        }

        return results;
    }

    private async Task<string> ComputeHashCoreAsync(
        string filePath,
        ChecksumAlgorithm algorithm,
        CancellationToken cancellationToken,
        Action<long, long> reportProgress)
    {
        cancellationToken.ThrowIfCancellationRequested();
        await using var stream = _fileService.OpenRead(filePath);
        const int bufferSize = 81920;
        var buffer = ArrayPool<byte>.Shared.Rent(bufferSize);
        var totalBytes = stream.CanSeek ? stream.Length : 0;
        var processedBytes = 0L;
        reportProgress?.Invoke(0, totalBytes);

        try
        {
            if (algorithm == ChecksumAlgorithm.Crc32)
            {
                uint crc = uint.MaxValue;
                int crcBytesRead;
                while ((crcBytesRead = await stream.ReadAsync(
                           buffer.AsMemory(0, bufferSize),
                           cancellationToken)) != 0)
                {
                    crc = UpdateCrc32(crc, buffer, crcBytesRead);
                    processedBytes += crcBytesRead;
                    reportProgress?.Invoke(processedBytes, totalBytes);
                }

                return (~crc).ToString("x8", CultureInfo.InvariantCulture);
            }

            using var hashAlgorithm = IncrementalHash.CreateHash(GetAlgorithmName(algorithm));
            int bytesRead;
            while ((bytesRead = await stream.ReadAsync(
                       buffer.AsMemory(0, bufferSize),
                       cancellationToken)) != 0)
            {
                hashAlgorithm.AppendData(buffer, 0, bytesRead);
                processedBytes += bytesRead;
                reportProgress?.Invoke(processedBytes, totalBytes);
            }

            var hash = hashAlgorithm.GetHashAndReset();
            return Convert.ToHexString(hash).ToLowerInvariant();
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(buffer);
        }
    }

    private static HashAlgorithmName GetAlgorithmName(ChecksumAlgorithm algorithm) => algorithm switch
    {
        ChecksumAlgorithm.Md5 => HashAlgorithmName.MD5,
        ChecksumAlgorithm.Sha1 => HashAlgorithmName.SHA1,
        ChecksumAlgorithm.Sha256 => HashAlgorithmName.SHA256,
        ChecksumAlgorithm.Sha512 => HashAlgorithmName.SHA512,
        _ => throw new ArgumentOutOfRangeException(nameof(algorithm), algorithm, null)
    };

    private static uint UpdateCrc32(uint crc, byte[] buffer, int count)
    {
        for (var index = 0; index < count; index++)
        {
            crc = Crc32Table[(int)((crc ^ buffer[index]) & 0xff)] ^ (crc >> 8);
        }

        return crc;
    }

    private static readonly uint[] Crc32Table = CreateCrc32Table();

    private static uint[] CreateCrc32Table()
    {
        var table = new uint[256];
        for (var index = 0; index < table.Length; index++)
        {
            var value = (uint)index;
            for (var bit = 0; bit < 8; bit++)
            {
                value = (value & 1) != 0
                    ? 0xedb88320U ^ (value >> 1)
                    : value >> 1;
            }

            table[index] = value;
        }

        return table;
    }

    private static void ReportProgress(
        IProgress<ChecksumProgress> progress,
        string filePath,
        int filesCompleted,
        int totalFiles,
        long bytesProcessed,
        long totalBytes) => progress?.Report(new ChecksumProgress
    {
        FilePath = filePath,
        FilesCompleted = filesCompleted,
        TotalFiles = totalFiles,
        BytesProcessed = bytesProcessed,
        TotalBytes = totalBytes
    });

    private static ManifestEntry ParseManifestLine(
        string line,
        int lineNumber,
        string manifestPath)
    {
        if (Path.GetExtension(manifestPath).Equals(".sfv", StringComparison.OrdinalIgnoreCase))
        {
            var trimmed = line.Trim();
            var sfvSeparatorIndex = trimmed.LastIndexOfAny(new[] {' ', '\t'});
            if (sfvSeparatorIndex <= 0)
            {
                throw new InvalidDataException($"Invalid SFV manifest line {lineNumber}.");
            }

            var relativePath = trimmed[..sfvSeparatorIndex].TrimEnd();
            var crc = trimmed[(sfvSeparatorIndex + 1)..].Trim();
            if (crc.Length != 8 || !crc.All(Uri.IsHexDigit) || string.IsNullOrWhiteSpace(relativePath))
            {
                throw new InvalidDataException($"Invalid SFV manifest line {lineNumber}.");
            }

            return new ManifestEntry(
                NormalizeLocalPath(relativePath),
                null,
                crc.ToLower(CultureInfo.InvariantCulture),
                ChecksumAlgorithm.Crc32);
        }

        var separatorIndex = line.IndexOf(' ');
        if (separatorIndex <= 0)
        {
            throw new InvalidDataException($"Invalid checksum manifest line {lineNumber}.");
        }

        var hash = line[..separatorIndex].Trim();
        var remainder = line[(separatorIndex + 1)..].TrimStart();
        if (remainder.StartsWith("*", StringComparison.Ordinal))
        {
            remainder = remainder[1..];
        }

        var algorithm = hash.Length switch
        {
            32 => ChecksumAlgorithm.Md5,
            40 => ChecksumAlgorithm.Sha1,
            64 => ChecksumAlgorithm.Sha256,
            128 => ChecksumAlgorithm.Sha512,
            _ => throw new InvalidDataException(
                $"Unsupported checksum length on manifest line {lineNumber}.")
        };

        if (!hash.All(Uri.IsHexDigit) || string.IsNullOrWhiteSpace(remainder))
        {
            throw new InvalidDataException($"Invalid checksum manifest line {lineNumber}.");
        }

        return new ManifestEntry(
            NormalizeLocalPath(remainder),
            null,
            hash.ToLower(CultureInfo.InvariantCulture),
            algorithm);
    }

    private static void ValidateManifestRelativePath(string relativePath)
    {
        if (string.IsNullOrWhiteSpace(relativePath)
            || Path.IsPathRooted(relativePath)
            || relativePath.IndexOfAny(new[] {'\r', '\n', '\0'}) >= 0)
        {
            throw new InvalidDataException($"Unsafe manifest path '{relativePath}'.");
        }

        var segments = relativePath.Split(
            new[] {'/', '\\'},
            StringSplitOptions.RemoveEmptyEntries);
        if (segments.Length == 0 || segments.Any(segment => segment == ".." || segment == "."))
        {
            throw new InvalidDataException($"Unsafe manifest path '{relativePath}'.");
        }
    }

    private static string GetContainedPath(string root, string relativePath)
    {
        var fullPath = Path.GetFullPath(Path.Combine(root, NormalizeLocalPath(relativePath)));
        var rootWithSeparator = Path.GetFullPath(root).TrimEnd(
            Path.DirectorySeparatorChar,
            Path.AltDirectorySeparatorChar) + Path.DirectorySeparatorChar;
        var comparison = OperatingSystem.IsWindows()
            ? StringComparison.OrdinalIgnoreCase
            : StringComparison.Ordinal;
        if (!fullPath.StartsWith(rootWithSeparator, comparison))
        {
            throw new InvalidDataException($"Manifest path '{relativePath}' escapes its directory.");
        }

        return fullPath;
    }

    private static void EnsureRegularFile(string filePath)
    {
        if (!File.Exists(filePath))
        {
            throw new FileNotFoundException("File was not found.", filePath);
        }

        if ((File.GetAttributes(filePath) & FileAttributes.ReparsePoint) != 0)
        {
            throw new InvalidDataException($"Symbolic-link file '{filePath}' is not allowed.");
        }
    }

    private static void EnsureNoReparsePoints(string root, string fullPath)
    {
        if ((File.GetAttributes(root) & FileAttributes.ReparsePoint) != 0)
        {
            throw new InvalidDataException(
                $"Manifest directory is a symbolic link or reparse point: '{root}'.");
        }

        var relativePath = Path.GetRelativePath(root, fullPath);
        var current = root;
        foreach (var segment in relativePath.Split(
                     new[] {Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar},
                     StringSplitOptions.RemoveEmptyEntries))
        {
            current = Path.Combine(current, segment);
            if ((File.GetAttributes(current) & FileAttributes.ReparsePoint) != 0)
            {
                throw new InvalidDataException(
                    $"Manifest path traverses symbolic link or reparse point '{current}'.");
            }
        }
    }

    private static ChecksumVerificationResult CreateResult(
        ManifestEntry entry,
        string actualHash,
        ChecksumVerificationStatus status,
        string message) => new()
    {
        RelativePath = entry.RelativePath,
        FullPath = entry.FullPath,
        ExpectedHash = entry.ExpectedHash,
        ActualHash = actualHash,
        Status = status,
        Message = message
    };

    private static string NormalizeManifestPath(string path) => path.Replace('\\', '/');

    private static string FormatManifestLine(
        string hash,
        string relativePath,
        ChecksumAlgorithm algorithm)
    {
        var normalizedPath = NormalizeManifestPath(relativePath);
        return algorithm == ChecksumAlgorithm.Crc32
            ? $"{normalizedPath} {hash.ToUpperInvariant()}"
            : $"{hash} *{normalizedPath}";
    }

    private static string NormalizeLocalPath(string path) => path
        .Replace('/', Path.DirectorySeparatorChar)
        .Replace('\\', Path.DirectorySeparatorChar);

    private static StringComparer GetPathComparer() => OperatingSystem.IsWindows()
        ? StringComparer.OrdinalIgnoreCase
        : StringComparer.Ordinal;

    private static void TryDelete(string path)
    {
        try
        {
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }
        catch
        {
            // Best-effort cleanup only.
        }
    }

    private sealed record ManifestEntry(
        string RelativePath,
        string FullPath,
        string ExpectedHash,
        ChecksumAlgorithm Algorithm);
}
