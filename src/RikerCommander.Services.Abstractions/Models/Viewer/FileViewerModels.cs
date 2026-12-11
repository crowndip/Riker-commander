using System.Collections.Generic;

namespace RikerCommander.Services.Abstractions.Models.Viewer;

public enum FileViewerMode
{
    Text,
    Hex
}

public sealed class FileViewerPage
{
    public string FilePath { get; init; }

    public long Offset { get; init; }

    public int BytesRead { get; init; }

    public long FileLength { get; init; }

    public string Content { get; init; }

    public string EncodingName { get; init; }

    public int PreambleLength { get; init; }

    public bool IsProbablyBinary { get; init; }

    public bool HasPreviousPage => Offset > 0;

    public bool HasNextPage => Offset + BytesRead < FileLength;
}

public sealed class FileViewerSearchResult
{
    public string Query { get; init; }

    public IReadOnlyList<int> CharacterOffsets { get; init; }

    public bool WasTruncated { get; init; }
}

public sealed class FileViewerSearchHit
{
    public FileViewerPage Page { get; init; }

    public int CharacterOffset { get; init; }

    public int CharacterLength { get; init; }

    public long ByteOffset { get; init; }

    public int ByteLength { get; init; }

    public bool Wrapped { get; init; }
}
