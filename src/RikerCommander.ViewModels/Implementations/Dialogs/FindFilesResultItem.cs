using System;
using System.IO;
using RikerCommander.Services.Abstractions.AdvancedSearch;

namespace RikerCommander.ViewModels.Implementations.Dialogs;

public enum SizeUnit
{
    Bytes,
    KiB,
    MiB,
    GiB
}

public enum AttributeChoice
{
    Any,
    Set,
    NotSet
}

/// <summary>Display model of one advanced-search hit.</summary>
public sealed class FindFilesResultItem
{
    public FindFilesResultItem(AdvancedSearchResult result)
    {
        Result = result;
    }

    public AdvancedSearchResult Result { get; }

    public string Name => Result.Name;

    public string FullPath => Result.FullPath;

    public string Container => Result.ContainerPath;

    public string Kind => Result.DatabaseTable != null ? "SQLite table" : Result.IsArchiveEntry
        ? (Result.IsDirectory ? "Archive folder" : "Archive entry")
        : (Result.IsDirectory ? "Folder" : "File");

    public string Table => Result.DatabaseTable?.Name ?? string.Empty;

    public string SizeText => Result.IsDirectory ? string.Empty : $"{Result.Size:N0} B";

    public string ModifiedText => Result.Modified?.ToString("g") ?? string.Empty;

    public string AttributesText => Result.Attributes is { } attributes
        ? FormatAttributes(attributes)
        : "n/a";

    public string Match => Result.MatchSummary;

    private static string FormatAttributes(FileAttributes attributes)
    {
        var text = string.Concat(
            (attributes & FileAttributes.ReadOnly) != 0 ? "R" : "-",
            (attributes & FileAttributes.Hidden) != 0 ? "H" : "-",
            (attributes & FileAttributes.System) != 0 ? "S" : "-",
            (attributes & FileAttributes.Archive) != 0 ? "A" : "-");
        return (attributes & FileAttributes.ReparsePoint) != 0 ? text + "L" : text;
    }
}
