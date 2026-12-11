namespace RikerCommander.Services.Abstractions.Models.Archive;

/// <summary>
/// Provider-neutral archive entry metadata used by the selective extraction UI.
/// Keys always use the path spelling stored in the archive.
/// </summary>
public sealed class ArchiveEntryInfo
{
    public string Key { get; }

    public bool IsDirectory { get; }

    public long Size { get; }

    public long CompressedSize { get; }

    public ArchiveEntryInfo(string key, bool isDirectory, long size, long compressedSize)
    {
        Key = key;
        IsDirectory = isDirectory;
        Size = size;
        CompressedSize = compressedSize;
    }
}