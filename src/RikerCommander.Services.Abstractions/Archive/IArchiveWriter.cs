using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace RikerCommander.Services.Abstractions.Archive;

public interface IArchiveWriter
{
    Task PackAsync(
        IReadOnlyList<string> files,
        IReadOnlyList<string> directories,
        string sourceDirectory,
        string outputFile,
        CancellationToken cancellationToken = default,
        IProgress<double> progress = null);
}