using System.Collections.Generic;
using System.Threading.Tasks;
using RikerCommander.Services.Abstractions.Models.Enums;

namespace RikerCommander.Services.Abstractions.Operations;

public interface IOperationsService
{
    void OpenFiles(IReadOnlyList<string> nodes);

    Task<bool> CopyAsync(IReadOnlyList<string> nodes, string destinationDirectory);

    Task<bool> CopyAsync(IReadOnlyDictionary<string, string> nodes);

    /// <summary>
    /// Queues a copy of explicit source to destination pairs, answering destination conflicts with the policy.
    /// </summary>
    Task<bool> CopyAsync(IReadOnlyDictionary<string, string> nodes, TransferConflictPolicy conflictPolicy);

    Task<bool> MoveAsync(IReadOnlyList<string> nodes, string destinationDirectory);

    Task<bool> MoveAsync(IReadOnlyDictionary<string, string> nodes);

    /// <summary>
    /// Queues a move of explicit source to destination pairs. Pairs that only change the letter case
    /// of the same item are renamed in place and never copied or deleted.
    /// </summary>
    Task<bool> MoveAsync(IReadOnlyDictionary<string, string> nodes, TransferConflictPolicy conflictPolicy);

    Task<bool> PackAsync(IReadOnlyList<string> nodes, string outputFilePath, ArchiveType archiveType,
        int compressionLevel = 5);

    Task<bool> ExtractAsync(string archivePath, string outputDirectory, ArchiveType archiveType);

    Task<bool> ExtractAsync(
        string archivePath,
        string outputDirectory,
        ArchiveType archiveType,
        IReadOnlyCollection<string> selectedEntries,
        string password = null);

    void CreateDirectory(string sourceDirectory, string directoryName);

    /// <summary>
    /// Creates the full directory path when missing and throws <see cref="System.IO.IOException"/> on failure.
    /// </summary>
    void EnsureDirectory(string directory);

    void CreateFile(string sourceDirectory, string fileName);

    Task<bool> RemoveAsync(IReadOnlyList<string> nodes);

    bool Rename(string path, string newName);
}