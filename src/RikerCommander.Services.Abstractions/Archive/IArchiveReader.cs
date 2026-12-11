using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using RikerCommander.Services.Abstractions.Models.Archive;

namespace RikerCommander.Services.Abstractions.Archive;

public interface IArchiveReader
{
    Task<IReadOnlyList<ArchiveEntryInfo>> ListEntriesAsync(
        string archivePath,
        CancellationToken cancellationToken = default);

    Task ExtractAsync(
        string archivePath,
        string outputDirectory,
        CancellationToken cancellationToken = default,
        IProgress<double> progress = null);

    Task ExtractSelectedAsync(
        string archivePath,
        string outputDirectory,
        IReadOnlyCollection<string> selectedEntries,
        CancellationToken cancellationToken = default,
        IProgress<double> progress = null);

    Task<ArchiveTestResult> TestAsync(
        string archivePath,
        CancellationToken cancellationToken = default,
        IProgress<double> progress = null);
}