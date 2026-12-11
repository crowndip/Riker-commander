using System.Collections.Generic;

namespace RikerCommander.Services.Abstractions.Models.Checksums;

public enum ChecksumAlgorithm
{
    Crc32,
    Md5,
    Sha1,
    Sha256,
    Sha512
}

public enum ChecksumVerificationStatus
{
    Verified,
    Mismatch,
    Missing,
    Rejected
}

public sealed class ChecksumManifestResult
{
    public string ManifestPath { get; init; }

    public int EntriesWritten { get; init; }
}

public sealed class ChecksumVerificationResult
{
    public string RelativePath { get; init; }

    public string FullPath { get; init; }

    public string ExpectedHash { get; init; }

    public string ActualHash { get; init; }

    public ChecksumVerificationStatus Status { get; init; }

    public string Message { get; init; }
}

public sealed class ChecksumDisplayItem
{
    public string FilePath { get; init; }

    public string FileName { get; init; }

    public string Hash { get; init; }

    public ChecksumVerificationStatus? Status { get; init; }

    public string Message { get; init; }
}
