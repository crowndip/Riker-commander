using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using RikerCommander.Extensions;
using RikerCommander.Services.Abstractions;
using RikerCommander.Services.Abstractions.Extensions;
using RikerCommander.Services.Abstractions.Models.Enums;
using RikerCommander.Services.Abstractions.Models.Operations;
using RikerCommander.Services.Abstractions.Operations;

namespace RikerCommander.Services.Operations;

public class OperationsService : IOperationsService
{
    private readonly IOperationsFactory _operationsFactory;
    private readonly IDirectoryService _directoryService;
    private readonly IResourceOpeningService _resourceOpeningService;
    private readonly IFileService _fileService;
    private readonly IPathService _pathService;
    private readonly IOperationsStateService _operationsStateService;
    private readonly ITransferQueueService _transferQueueService;

    public OperationsService(
        IOperationsFactory operationsFactory,
        IDirectoryService directoryService,
        IResourceOpeningService resourceOpeningService,
        IFileService fileService,
        IPathService pathService,
        IOperationsStateService operationsStateService,
        ITransferQueueService transferQueueService)
    {
        _operationsFactory = operationsFactory;
        _directoryService = directoryService;
        _resourceOpeningService = resourceOpeningService;
        _fileService = fileService;
        _pathService = pathService;
        _operationsStateService = operationsStateService;
        _transferQueueService = transferQueueService;
    }

    public void OpenFiles(IReadOnlyList<string> files) => files.ForEach(_resourceOpeningService.Open);

    public async Task<bool> CopyAsync(IReadOnlyList<string> nodes, string destinationDirectory)
    {
        if (IsDestinationInsideSource(nodes, destinationDirectory))
        {
            return false;
        }

        var settings = GetBinaryFileSystemOperationSettings(nodes, destinationDirectory);
        return await _transferQueueService.EnqueueAsync(OperationType.Copy, settings);
    }

    public async Task<bool> MoveAsync(IReadOnlyList<string> nodes, string destinationDirectory)
    {
        if (IsDestinationInsideSource(nodes, destinationDirectory))
        {
            return false;
        }

        var settings = GetBinaryFileSystemOperationSettings(nodes, destinationDirectory);
        return await _transferQueueService.EnqueueAsync(OperationType.Move, settings);
    }

    public Task<bool> CopyAsync(IReadOnlyDictionary<string, string> nodes) =>
        CopyAsync(nodes, TransferConflictPolicy.Ask);

    public async Task<bool> CopyAsync(IReadOnlyDictionary<string, string> nodes, TransferConflictPolicy conflictPolicy)
    {
        var settings = await Task.Run(() => GetBinaryFileSystemOperationSettings(nodes, conflictPolicy));
        return await _transferQueueService.EnqueueAsync(OperationType.Copy, settings);
    }

    public Task<bool> MoveAsync(IReadOnlyDictionary<string, string> nodes) =>
        MoveAsync(nodes, TransferConflictPolicy.Ask);

    public async Task<bool> MoveAsync(IReadOnlyDictionary<string, string> nodes, TransferConflictPolicy conflictPolicy)
    {
        var renames = new List<KeyValuePair<string, string>>();
        var transfers = new Dictionary<string, string>();
        foreach (var pair in nodes)
        {
            if (PhysicalPath.IsCaseOnlyRename(pair.Key, pair.Value))
            {
                renames.Add(pair);
            }
            else
            {
                transfers.Add(pair.Key, pair.Value);
            }
        }

        // Case-only renames address the same item; copying and then deleting the source would destroy it.
        foreach (var rename in renames)
        {
            if (!await Task.Run(() => RenameCaseOnly(rename.Key, rename.Value)))
            {
                return false;
            }
        }

        if (transfers.Count == 0)
        {
            return true;
        }

        var settings = await Task.Run(() => GetBinaryFileSystemOperationSettings(transfers, conflictPolicy));
        return await _transferQueueService.EnqueueAsync(OperationType.Move, settings);
    }

    public async Task<bool> PackAsync(IReadOnlyList<string> nodes, string outputFilePath, ArchiveType archiveType,
        int compressionLevel = 5)
    {
        var settings = GetPackOperationSettings(nodes, outputFilePath, archiveType, compressionLevel);
        var packOperation = _operationsFactory.CreatePackOperation(settings);
        _operationsStateService.AddOperation(packOperation);

        await packOperation.RunAsync();

        return IsSuccessful(packOperation);
    }

    public Task<bool> ExtractAsync(string archivePath, string outputDirectory, ArchiveType archiveType) =>
        ExtractAsync(archivePath, outputDirectory, archiveType, null);

    public async Task<bool> ExtractAsync(
        string archivePath,
        string outputDirectory,
        ArchiveType archiveType,
        IReadOnlyCollection<string> selectedEntries,
        string password = null)
    {
        var settings = GetExtractOperationSettings(archivePath, outputDirectory, archiveType, selectedEntries, password);
        var extractOperation = _operationsFactory.CreateExtractOperation(settings);
        _operationsStateService.AddOperation(extractOperation);

        await extractOperation.RunAsync();

        return IsSuccessful(extractOperation);
    }

    public async Task<bool> RemoveAsync(IReadOnlyList<string> nodes)
    {
        var settings = GetUnaryFileSystemOperationSettings(nodes);
        var deleteOperation = _operationsFactory.CreateDeleteOperation(settings);
        _operationsStateService.AddOperation(deleteOperation);

        await deleteOperation.RunAsync();

        return IsSuccessful(deleteOperation);
    }

    public bool Rename(string path, string newName)
    {
        if (_fileService.CheckIfExists(path))
        {
            return _fileService.Rename(path, newName);
        }

        return _directoryService.CheckIfExists(path) && _directoryService.Rename(path, newName);
    }

    public void CreateDirectory(string sourceDirectory, string directoryName)
    {
        var fullPath = _pathService.Combine(sourceDirectory, directoryName);

        _directoryService.Create(fullPath);
    }

    public void EnsureDirectory(string directory)
    {
        if (_directoryService.CheckIfExists(directory))
        {
            return;
        }

        if (!_directoryService.Create(directory) || !_directoryService.CheckIfExists(directory))
        {
            throw new IOException($"The destination directory could not be created: '{directory}'.");
        }
    }

    public void CreateFile(string sourceDirectory, string fileName)
    {
        var fullPath = _pathService.Combine(sourceDirectory, fileName);

        _fileService.CreateFile(fullPath);
    }

    private static bool IsSuccessful(IStatefulOperation operation) => operation.State.IsSuccessful();

    private BinaryFileSystemOperationSettings GetBinaryFileSystemOperationSettings(
        IReadOnlyList<string> nodes, string outputDirectory)
    {
        var (files, directories) = Split(nodes);
        var sourceDirectory = GetCommonRootDirectory(nodes);
        var filesInDirectories = directories.SelectMany(_directoryService.GetFilesRecursively);
        var emptyDirectories = directories
            .SelectMany(_directoryService.GetEmptyDirectoriesRecursively)
            .Select(d => GetDestinationPath(sourceDirectory, d, outputDirectory))
            .ToArray();
        var filePathsDictionary = filesInDirectories
            .Concat(files)
            .ToDictionary(
                f => f,
                f => GetDestinationPath(sourceDirectory, f, outputDirectory));
        var outputTopLevelFiles = files
            .Select(f => GetDestinationPath(sourceDirectory, f, outputDirectory))
            .ToArray();
        var outputTopLevelDirectories = directories
            .Select(f => GetDestinationPath(sourceDirectory, f, outputDirectory))
            .ToArray();

        return new BinaryFileSystemOperationSettings(directories, files, outputTopLevelDirectories,
            outputTopLevelFiles, filePathsDictionary, emptyDirectories, sourceDirectory, outputDirectory);
    }

    private BinaryFileSystemOperationSettings GetBinaryFileSystemOperationSettings(
        IReadOnlyDictionary<string, string> nodes, TransferConflictPolicy conflictPolicy)
    {
        var (files, directories) = Split(nodes.Keys.ToArray());
        var sourceDirectory = GetCommonRootDirectory(nodes.Keys.ToArray());

        var emptyDirectories = new List<string>();
        var filePathsDictionary = files.ToDictionary(f => f, f => nodes[f]);
        foreach (var directory in directories)
        {
            var filesInDirectory = _directoryService.GetFilesRecursively(directory);
            var outputDirectory = nodes[directory];

            filesInDirectory.ForEach(f =>
                filePathsDictionary[f] = GetDestinationPath(directory, f, outputDirectory));
            var innerEmptyDirectories = _directoryService
                .GetEmptyDirectoriesRecursively(directory)
                .Select(d => GetDestinationPath(directory, d, outputDirectory));
            emptyDirectories.AddRange(innerEmptyDirectories);
        }

        var outputTopLevelFiles = files
            .Select(f => nodes[f])
            .ToArray();
        var outputTopLevelDirectories = directories
            .Select(f => nodes[f])
            .ToArray();

        return new BinaryFileSystemOperationSettings(directories, files, outputTopLevelDirectories,
            outputTopLevelFiles, filePathsDictionary, emptyDirectories, sourceDirectory,
            conflictPolicy: conflictPolicy);
    }

    // A directory copied or moved into itself (or through an alias of itself) would recurse or lose data.
    private bool IsDestinationInsideSource(IReadOnlyList<string> nodes, string destinationDirectory) =>
        nodes.Any(node => _directoryService.CheckIfExists(node) &&
            (PhysicalPath.AreSame(node, destinationDirectory) || PhysicalPath.IsInside(destinationDirectory, node)));

    private bool RenameCaseOnly(string source, string destination)
    {
        var sourcePath = Path.TrimEndingDirectorySeparator(Path.GetFullPath(source));
        var parent = Path.GetDirectoryName(sourcePath);
        var originalName = Path.GetFileName(sourcePath);
        var finalName = Path.GetFileName(Path.TrimEndingDirectorySeparator(Path.GetFullPath(destination)));
        string temporaryName;
        string temporaryPath;
        do
        {
            temporaryName = $"{originalName}.rikercommander-rename-{Guid.NewGuid():N}.tmp";
            temporaryPath = Path.Combine(parent, temporaryName);
        }
        while (_fileService.CheckIfExists(temporaryPath) || _directoryService.CheckIfExists(temporaryPath));

        // A case-insensitive file system refuses a direct same-name rename of directories,
        // so the item is parked under a unique name first and restored if the second step fails.
        if (!Rename(sourcePath, temporaryName))
        {
            return false;
        }

        if (Rename(temporaryPath, finalName))
        {
            return true;
        }

        Rename(temporaryPath, originalName);
        return false;
    }

    private UnaryFileSystemOperationSettings GetUnaryFileSystemOperationSettings(IReadOnlyList<string> nodes)
    {
        var (files, directories) = Split(nodes);
        var sourceDirectory = GetCommonRootDirectory(nodes);

        return new UnaryFileSystemOperationSettings(directories, files, sourceDirectory);
    }

    private PackOperationSettings GetPackOperationSettings(IReadOnlyList<string> nodes, string outputFilePath,
        ArchiveType archiveType, int compressionLevel)
    {
        var (files, directories) = Split(nodes);
        var sourceDirectory = _pathService.GetCommonRootDirectory(nodes);
        var targetDirectory = _pathService.GetParentDirectory(outputFilePath);

        return new PackOperationSettings(directories, files, outputFilePath, sourceDirectory,
            targetDirectory, archiveType, compressionLevel);
    }

    private static ExtractArchiveOperationSettings GetExtractOperationSettings(
        string archivePath,
        string outputDirectory,
        ArchiveType archiveType,
        IReadOnlyCollection<string> selectedEntries,
        string password = null) =>
        new(archivePath, outputDirectory, archiveType, selectedEntries, password);

    private string GetDestinationPath(string sourceDirectory,
        string sourcePath, string destinationDirectory)
    {
        var relativeSourcePath = _pathService.GetRelativePath(sourceDirectory, sourcePath);

        return _pathService.Combine(destinationDirectory, relativeSourcePath);
    }

    private (string[] Files, string[] Directories) Split(IReadOnlyList<string> nodes)
    {
        var files = nodes
            .Where(_fileService.CheckIfExists)
            .ToArray();
        var directories = nodes
            .Where(_directoryService.CheckIfExists)
            .ToArray();

        return (files, directories);
    }

    private string GetCommonRootDirectory(IReadOnlyList<string> nodes) =>
        _pathService.GetCommonRootDirectory(nodes);
}