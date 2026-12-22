using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using RikerCommander.Services.Abstractions.Models.Enums;
using RikerCommander.Services.Abstractions.Models.Archive;

namespace RikerCommander.Services.Abstractions.Archive;

public interface IArchiveService
{
    Task PackAsync(IReadOnlyList<string> nodes, string outputFile, ArchiveType archiveType,
        int compressionLevel = 5);

    Task ExtractToNewDirectoryAsync(string archivePath);

    Task ExtractAsync(string archivePath, string outputDirectory = null);

    Task ExtractSelectedAsync(
        string archivePath,
        string outputDirectory,
        IReadOnlyCollection<string> selectedEntries);

    Task<IReadOnlyList<ArchiveEntryInfo>> ListEntriesAsync(
        string archivePath,
        CancellationToken cancellationToken = default);

    Task<ArchiveTestResult> TestAsync(
        string archivePath,
        CancellationToken cancellationToken = default,
        IProgress<double> progress = null);

    bool CheckIfNodeIsArchive(string nodePath);
}