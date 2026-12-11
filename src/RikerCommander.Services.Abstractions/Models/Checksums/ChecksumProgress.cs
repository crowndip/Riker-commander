using System;

namespace RikerCommander.Services.Abstractions.Models.Checksums;

/// <summary>
/// Describes progress for a checksum calculation, manifest creation, or
/// manifest verification operation.
/// </summary>
public sealed class ChecksumProgress
{
    public string FilePath { get; init; }

    public int FilesCompleted { get; init; }

    public int TotalFiles { get; init; }

    public long BytesProcessed { get; init; }

    public long TotalBytes { get; init; }

    public double Fraction
    {
        get
        {
            if (TotalFiles <= 0)
            {
                return 0;
            }

            var currentFileFraction = TotalBytes > 0
                ? Math.Clamp((double) BytesProcessed / TotalBytes, 0, 1)
                : 0;

            return Math.Clamp(
                (FilesCompleted + currentFileFraction) / TotalFiles,
                0,
                1);
        }
    }
}