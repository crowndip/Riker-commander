using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using RikerCommander.Services.Abstractions.Models.Checksums;

namespace RikerCommander.Services.Abstractions;

public interface IChecksumService
{
    Task<string> ComputeHashAsync(
        string filePath,
        ChecksumAlgorithm algorithm,
        CancellationToken cancellationToken = default,
        IProgress<ChecksumProgress> progress = null);

    Task<ChecksumManifestResult> CreateManifestAsync(
        IReadOnlyList<string> filePaths,
        string manifestPath,
        ChecksumAlgorithm algorithm,
        CancellationToken cancellationToken = default,
        IProgress<ChecksumProgress> progress = null);

    Task<IReadOnlyList<ChecksumVerificationResult>> VerifyManifestAsync(
        string manifestPath,
        CancellationToken cancellationToken = default,
        IProgress<ChecksumProgress> progress = null);
}
