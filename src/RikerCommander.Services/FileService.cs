using System;
using System.Buffers;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;
using RikerCommander.Extensions;
using RikerCommander.Services.Abstractions;
using RikerCommander.Services.Abstractions.Models;
using RikerCommander.Services.Abstractions.Models.Enums;
using RikerCommander.Services.Abstractions.Specifications;
using RikerCommander.Services.Environment.Interfaces;
using Microsoft.Extensions.Logging;

namespace RikerCommander.Services;

public class FileService : IFileService
{
    private readonly IPathService _pathService;
    private readonly IEnvironmentFileService _environmentFileService;
    private readonly ILogger _logger;

    public FileService(
        IPathService pathService,
        IEnvironmentFileService environmentFileService,
        ILogger logger)
    {
        _pathService = pathService;
        _environmentFileService = environmentFileService;
        _logger = logger;
    }

    public IReadOnlyList<FileModel> GetFiles(string directory, ISpecification<FileModel> specification = null) =>
        _environmentFileService
            .GetFiles(directory)
            .Select(CreateFrom)
            .WhereNotNull()
            .Where(f => specification?.IsSatisfiedBy(f) ?? true)
            .ToArray();

    public IReadOnlyList<FileModel> GetFiles(IEnumerable<string> files) =>
        files.Select(CreateFrom).WhereNotNull().ToArray();

    public FileModel GetFile(string file) => CreateFrom(file);

    public bool CheckIfExists(string file) => _environmentFileService.CheckIfExists(file);

    public async Task<bool> CopyAsync(
        string source,
        string destination,
        CancellationToken cancellationToken,
        bool overwrite,
        IProgress<double> progress = null)
    {
        cancellationToken.ThrowIfCancellationRequested();

        if (CheckIfExists(destination) && !overwrite)
        {
            return false;
        }

        cancellationToken.ThrowIfCancellationRequested();

        var temporaryDestination = CreateTemporaryDestination(destination);
        try
        {
            byte[] sourceHash;
            await using (var readStream = _environmentFileService.OpenRead(source))
            await using (var writeStream = _environmentFileService.OpenWrite(temporaryDestination))
            {
                sourceHash = await CopyStreamAsync(readStream, writeStream, progress, cancellationToken);
                await writeStream.FlushAsync(cancellationToken);
                if (writeStream is FileStream fileStream)
                {
                    // Flush through the operating-system cache before verifying and
                    // committing the staged file. This narrows the window in which a
                    // reported successful copy exists only in volatile buffers.
                    fileStream.Flush(true);
                }
            }

            await VerifyTemporaryFileAsync(
                temporaryDestination,
                sourceHash,
                progress,
                cancellationToken);
            CopyMetadata(source, temporaryDestination, cancellationToken);
            cancellationToken.ThrowIfCancellationRequested();
            _environmentFileService.Move(temporaryDestination, destination, overwrite);
            progress?.Report(1);
        }
        catch (OperationCanceledException)
        {
            DeleteTemporaryFile(temporaryDestination);
            _logger.LogInformation(
                $"Cancelled file copy {source} to {destination} (overwrite: {overwrite})");

            throw;
        }
        catch (Exception ex)
        {
            DeleteTemporaryFile(temporaryDestination);
            _logger.LogError(
                $"Failed to copy file {source} to {destination} (overwrite: {overwrite}) with error {ex}");

            return false;
        }

        return true;
    }

    private static async Task<byte[]> CopyStreamAsync(
        Stream source,
        Stream destination,
        IProgress<double> progress,
        CancellationToken cancellationToken)
    {
        const int bufferSize = 81920;
        var buffer = ArrayPool<byte>.Shared.Rent(bufferSize);
        var totalBytes = source.CanSeek ? source.Length : -1;
        var copiedBytes = 0L;
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        progress?.Report(0);

        try
        {
            int bytesRead;
            while ((bytesRead = await source.ReadAsync(
                       buffer.AsMemory(0, bufferSize),
                       cancellationToken)) != 0)
            {
                hash.AppendData(buffer, 0, bytesRead);
                await destination.WriteAsync(
                    buffer.AsMemory(0, bytesRead),
                    cancellationToken);
                copiedBytes += bytesRead;

                if (totalBytes > 0)
                {
                    // Reserve the final twenty percent for read-back verification,
                    // metadata, and the atomic destination commit.
                    progress?.Report(Math.Min(0.80, (double) copiedBytes / totalBytes * 0.80));
                }
            }

            return hash.GetHashAndReset();
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(buffer);
        }
    }

    private async Task VerifyTemporaryFileAsync(
        string temporaryDestination,
        byte[] expectedHash,
        IProgress<double> progress,
        CancellationToken cancellationToken)
    {
        const int bufferSize = 81920;
        var buffer = ArrayPool<byte>.Shared.Rent(bufferSize);
        await using var stream = _environmentFileService.OpenRead(temporaryDestination);
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        var totalBytes = stream.CanSeek ? stream.Length : -1;
        var verifiedBytes = 0L;

        try
        {
            int bytesRead;
            while ((bytesRead = await stream.ReadAsync(
                       buffer.AsMemory(0, bufferSize),
                       cancellationToken)) != 0)
            {
                hash.AppendData(buffer, 0, bytesRead);
                verifiedBytes += bytesRead;
                if (totalBytes > 0)
                {
                    progress?.Report(Math.Min(
                        0.99,
                        0.80 + (double) verifiedBytes / totalBytes * 0.19));
                }
            }

            var actualHash = hash.GetHashAndReset();
            if (!CryptographicOperations.FixedTimeEquals(expectedHash, actualHash))
            {
                throw new IOException(
                    $"Copy verification failed for staged file '{temporaryDestination}'.");
            }

            progress?.Report(0.99);
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(buffer);
        }
    }

    private string CreateTemporaryDestination(string destination)
    {
        string temporaryDestination;

        do
        {
            temporaryDestination = $"{destination}.rikercommander-copy-{Guid.NewGuid():N}.tmp";
        }
        while (_environmentFileService.CheckIfExists(temporaryDestination));

        return temporaryDestination;
    }

    private void DeleteTemporaryFile(string temporaryDestination)
    {
        try
        {
            if (_environmentFileService.CheckIfExists(temporaryDestination))
            {
                try
                {
                    _environmentFileService.SetAttributes(temporaryDestination, FileAttributes.Normal);
                }
                catch
                {
                    // Best effort only: not every platform supports every attribute.
                }

                _environmentFileService.Delete(temporaryDestination);
            }
        }
        catch (Exception ex)
        {
            _logger.LogError($"Failed to clean up temporary copy file {temporaryDestination} with error {ex}");
        }
    }

    public bool Remove(string file)
    {
        try
        {
            _environmentFileService.Delete(file);
        }
        catch (Exception ex)
        {
            _logger.LogError($"Failed to remove file {file} with error {ex}");

            return false;
        }

        return true;
    }

    public bool Rename(string filePath, string newName)
    {
        var parentDirectory = _pathService.GetParentDirectory(filePath);
        var newFilePath = _pathService.Combine(parentDirectory, newName);

        try
        {
            _environmentFileService.Move(filePath, newFilePath);
        }
        catch (Exception ex)
        {
            _logger.LogError($"Failed to rename file {filePath} to {newName} with error {ex}");

            return false;
        }

        return true;
    }

    public Task WriteTextAsync(string filePath, string text) =>
        _environmentFileService.WriteTextAsync(filePath, text);

    public Task WriteBytesAsync(string filePath, byte[] bytes) =>
        _environmentFileService.WriteBytesAsync(filePath, bytes);

    public void CreateFile(string filePath)
    {
        try
        {
            _environmentFileService.Create(filePath);
        }
        catch (Exception ex)
        {
            _logger.LogError($"Failed to create file {filePath} with error {ex}");
        }
    }

    public Stream OpenRead(string filePath) => _environmentFileService.OpenRead(filePath);

    public Stream OpenWrite(string filePath) => _environmentFileService.OpenWrite(filePath);

    private FileModel CreateFrom(string file)
    {
        try
        {
            var fileInfo = _environmentFileService.GetFile(file);
            var fileModel = new FileModel
            {
                Name = fileInfo.Name,
                FullPath = _pathService.RightTrimPathSeparators(fileInfo.FullName),
                LastModifiedDateTime = fileInfo.LastWriteTime,
                Type = GetFileType(fileInfo),
                SizeBytes = fileInfo.Length,
                Extension = _pathService.GetExtension(fileInfo.Name),
                LastAccessDateTime = fileInfo.LastAccessTime,
                CreatedDateTime = fileInfo.CreationTime
            };

            return fileModel;
        }
        catch
        {
            return null;
        }
    }
    
    private void CopyMetadata(string source, string destination, CancellationToken cancellationToken)
    {
        CopyAttributes(source, destination, cancellationToken);
        CopyDates(source, destination, cancellationToken);
    }

    private void CopyAttributes(string source, string destination, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var sourceAttributes = _environmentFileService.GetAttributes(source);
        _environmentFileService.SetAttributes(destination, sourceAttributes);
    }
    
    private void CopyDates(string source, string destination, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var sourceCreateDate = _environmentFileService.GetCreationTimeUtc(source);
        _environmentFileService.SetCreationTimeUtc(destination, sourceCreateDate);
        
        var sourceLastWriteDate = _environmentFileService.GetLastWriteTimeUtc(source);
        _environmentFileService.SetLastWriteTimeUtc(destination, sourceLastWriteDate);
    }

    private static FileType GetFileType(FileSystemInfo fileInfo) =>
        fileInfo.Attributes.HasFlag(FileAttributes.ReparsePoint) ? FileType.Link : FileType.RegularFile;
}