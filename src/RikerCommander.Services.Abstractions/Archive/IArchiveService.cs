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

    Task ExtractAsync(string archivePath, string outputDirectory = null, string password = null);

    Task ExtractSelectedAsync(
        string archivePath,
        string outputDirectory,
        IReadOnlyCollection<string> selectedEntries,
        string password = null);

    Task<IReadOnlyList<ArchiveEntryInfo>> ListEntriesAsync(
        string archivePath,
        string password = null,
        CancellationToken cancellationToken = default);

    Task<ArchiveTestResult> TestAsync(
        string archivePath,
        string password = null,
        CancellationToken cancellationToken = default,
        IProgress<double> progress = null);

    bool CheckIfNodeIsArchive(string nodePath);
}