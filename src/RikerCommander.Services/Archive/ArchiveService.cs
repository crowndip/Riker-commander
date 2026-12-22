using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using RikerCommander.Services.Abstractions;
using RikerCommander.Services.Abstractions.Archive;
using RikerCommander.Services.Abstractions.Models.Archive;
using RikerCommander.Services.Abstractions.Models.Enums;
using RikerCommander.Services.Abstractions.Operations;

namespace RikerCommander.Services.Archive;

public class ArchiveService : IArchiveService
{
    private readonly IArchiveTypeMapper _archiveTypeMapper;
    private readonly IPathService _pathService;
    private readonly IOperationsService _operationsService;
    private readonly IFileNameGenerationService _fileNameGenerationService;
    private readonly IArchiveProcessorFactory _archiveProcessorFactory;

    public ArchiveService(
        IArchiveTypeMapper archiveTypeMapper,
        IPathService pathService,
        IOperationsService operationsService,
        IFileNameGenerationService fileNameGenerationService,
        IArchiveProcessorFactory archiveProcessorFactory)
    {
        _archiveTypeMapper = archiveTypeMapper;
        _pathService = pathService;
        _operationsService = operationsService;
        _fileNameGenerationService = fileNameGenerationService;
        _archiveProcessorFactory = archiveProcessorFactory;
    }

    public Task PackAsync(IReadOnlyList<string> nodes, string outputFile, ArchiveType archiveType,
        int compressionLevel = 5) =>
        _operationsService.PackAsync(nodes, outputFile, archiveType, compressionLevel);

    public async Task ExtractToNewDirectoryAsync(string archivePath)
    {
        var cleanedUpArchivePath = CleanupArchivePath(archivePath);
        var fullName = _fileNameGenerationService.GenerateFullNameWithoutExtension(cleanedUpArchivePath);

        await ExtractAsync(archivePath, fullName);
    }

    public async Task ExtractAsync(string archivePath, string outputDirectory = null, string password = null)
    {
        if (!CheckIfNodeIsArchive(archivePath))
        {
            throw new InvalidOperationException($"{archivePath} is not an archive!");
        }

        outputDirectory ??= _pathService.GetParentDirectory(archivePath);
        // ReSharper disable once PossibleInvalidOperationException
        var archiveType = _archiveTypeMapper.GetArchiveTypeFrom(archivePath).Value;

        await _operationsService.ExtractAsync(archivePath, outputDirectory, archiveType, null, password);
    }

    public async Task ExtractSelectedAsync(
        string archivePath,
        string outputDirectory,
        IReadOnlyCollection<string> selectedEntries,
        string password = null)
    {
        if (selectedEntries is null)
        {
            throw new ArgumentNullException(nameof(selectedEntries));
        }

        var archiveType = GetArchiveType(archivePath);
        await _operationsService.ExtractAsync(
            archivePath,
            outputDirectory,
            archiveType,
            selectedEntries,
            password);
    }

    public Task<IReadOnlyList<ArchiveEntryInfo>> ListEntriesAsync(
        string archivePath,
        string password = null,
        CancellationToken cancellationToken = default)
    {
        var reader = _archiveProcessorFactory.CreateReader(GetArchiveType(archivePath), password);
        return reader.ListEntriesAsync(archivePath, cancellationToken);
    }

    public Task<ArchiveTestResult> TestAsync(
        string archivePath,
        string password = null,
        CancellationToken cancellationToken = default,
        IProgress<double> progress = null)
    {
        var reader = _archiveProcessorFactory.CreateReader(GetArchiveType(archivePath), password);
        return reader.TestAsync(archivePath, cancellationToken, progress);
    }

    public bool CheckIfNodeIsArchive(string nodePath) =>
        _archiveTypeMapper.GetArchiveTypeFrom(nodePath).HasValue;

    private ArchiveType GetArchiveType(string archivePath)
    {
        if (!CheckIfNodeIsArchive(archivePath))
        {
            throw new InvalidOperationException($"{archivePath} is not an archive!");
        }

        return _archiveTypeMapper.GetArchiveTypeFrom(archivePath).Value;
    }

    private static string CleanupArchivePath(string archivePath) =>
        archivePath.Replace(".tar", string.Empty);
}