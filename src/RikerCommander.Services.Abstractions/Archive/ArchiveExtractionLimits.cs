namespace RikerCommander.Services.Abstractions.Archive;

/// <summary>
/// Resource limits applied while extracting untrusted archives.
/// </summary>
public sealed class ArchiveExtractionLimits
{
    public const int DefaultMaxEntries = 10000;
    public const long DefaultMaxEntryBytes = 2L * 1024 * 1024 * 1024;
    public const long DefaultMaxTotalBytes = 10L * 1024 * 1024 * 1024;

    public int MaxEntries { get; init; } = DefaultMaxEntries;

    public long MaxEntryBytes { get; init; } = DefaultMaxEntryBytes;

    public long MaxTotalBytes { get; init; } = DefaultMaxTotalBytes;

    public void Validate()
    {
        if (MaxEntries <= 0)
        {
            throw new System.ArgumentOutOfRangeException(nameof(MaxEntries));
        }

        if (MaxEntryBytes <= 0)
        {
            throw new System.ArgumentOutOfRangeException(nameof(MaxEntryBytes));
        }

        if (MaxTotalBytes <= 0)
        {
            throw new System.ArgumentOutOfRangeException(nameof(MaxTotalBytes));
        }
    }
}
