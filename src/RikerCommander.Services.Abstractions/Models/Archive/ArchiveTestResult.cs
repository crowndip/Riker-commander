namespace RikerCommander.Services.Abstractions.Models.Archive;

public sealed class ArchiveTestResult
{
    public int EntryCount { get; }

    public int FileCount { get; }

    public long ExpandedBytes { get; }

    public ArchiveTestResult(int entryCount, int fileCount, long expandedBytes)
    {
        EntryCount = entryCount;
        FileCount = fileCount;
        ExpandedBytes = expandedBytes;
    }
}