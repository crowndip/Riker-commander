using System;
using System.Collections.Generic;
using System.IO;
using RikerCommander.Services.Abstractions.Models.Databases;

namespace RikerCommander.Services.Abstractions.AdvancedSearch;

public enum AdvancedSearchDateField
{
    Modified,
    Created,
    Accessed
}

public enum AdvancedSearchTextEncoding
{
    AutoDetect,
    Utf8,
    Utf16LittleEndian,
    Utf16BigEndian,
    Utf32LittleEndian,
    Utf32BigEndian,
    Ascii,
    Iso8859_1,
    Windows874,
    Windows1250,
    Windows1251,
    Windows1252,
    Windows1253,
    Windows1254,
    Windows1255,
    Windows1256,
    Windows1257,
    Windows1258,
    Dos437,
    Dos850,
    Dos852,
    Dos866,
    Iso8859_2,
    Iso8859_5,
    Iso8859_7,
    Iso8859_9,
    Iso8859_15,
    Koi8R,
    Koi8U,
    ShiftJis,
    EucJp,
    Gb2312,
    Big5,
    EucKr,
    Dos737,
    Dos775,
    Dos855,
    Dos857,
    Dos858,
    Dos860,
    Dos861,
    Dos863,
    Dos865,
    Dos869,
    Iso8859_3,
    Iso8859_4,
    Iso8859_6,
    Iso8859_8,
    Iso8859_13
}

public enum AdvancedSearchIssueSeverity
{
    /// <summary>Informational note about how the search was interpreted.</summary>
    Info,

    /// <summary>Something was skipped or truncated, so results may be incomplete.</summary>
    Warning,

    /// <summary>An item could not be read.</summary>
    Error
}

/// <summary>
/// Immutable-by-convention description of a local advanced search.
/// </summary>
public sealed class AdvancedSearchCriteria
{
    public const int DefaultMaxResults = 10000;
    public const long DefaultMaxContentBytesPerFile = 512L * 1024 * 1024;
    public const long DefaultMaxArchiveEntryBytes = 64L * 1024 * 1024;
    public const long DefaultMaxArchiveTotalBytes = 2L * 1024 * 1024 * 1024;
    public const int DefaultMaxArchiveEntries = 100000;
    public const int DefaultMaxDepth = 128;
    public const int MaximumContentTextLength = 1024;

    public string RootDirectory { get; init; } = string.Empty;

    /// <summary>
    /// Include masks separated by ';' optionally followed by '|' and exclude masks.
    /// Blank (or *.*) matches every name. '?' is exactly one character.
    /// </summary>
    public string NameMasks { get; init; } = string.Empty;

    public bool NameCaseSensitive { get; init; }

    public bool IncludeSubdirectories { get; init; } = true;

    public bool IncludeDirectories { get; init; }

    public string ContentText { get; init; } = string.Empty;

    public bool ContentCaseSensitive { get; init; }

    public AdvancedSearchTextEncoding ContentEncoding { get; init; } = AdvancedSearchTextEncoding.AutoDetect;

    public long? MinSizeBytes { get; init; }

    public long? MaxSizeBytes { get; init; }

    public AdvancedSearchDateField DateField { get; init; } = AdvancedSearchDateField.Modified;

    /// <summary>Inclusive lower bound, local time.</summary>
    public DateTime? DateFrom { get; init; }

    /// <summary>Inclusive upper bound, local time.</summary>
    public DateTime? DateTo { get; init; }

    public FileAttributes RequiredAttributes { get; init; }

    public FileAttributes ExcludedAttributes { get; init; }

    public bool SearchArchives { get; init; }

    public bool SearchSqliteDatabases { get; init; }

    public int MaxResults { get; init; } = DefaultMaxResults;

    public int MaxDepth { get; init; } = DefaultMaxDepth;

    public long MaxContentBytesPerFile { get; init; } = DefaultMaxContentBytesPerFile;

    public long MaxArchiveEntryBytes { get; init; } = DefaultMaxArchiveEntryBytes;

    public long MaxArchiveTotalBytes { get; init; } = DefaultMaxArchiveTotalBytes;

    public int MaxArchiveEntries { get; init; } = DefaultMaxArchiveEntries;

    public bool HasContentFilter => !string.IsNullOrEmpty(ContentText);

    public bool HasAttributeFilter => RequiredAttributes != 0 || ExcludedAttributes != 0;

    public bool HasSizeFilter => MinSizeBytes.HasValue || MaxSizeBytes.HasValue;

    public bool HasDateFilter => DateFrom.HasValue || DateTo.HasValue;

    /// <summary>Returns the first validation problem or null when the criteria are usable.</summary>
    public string Validate()
    {
        if (string.IsNullOrWhiteSpace(RootDirectory))
        {
            return "Choose a directory to search in.";
        }

        try
        {
            _ = new FileNameFilter(NameMasks, NameCaseSensitive);
        }
        catch (ArgumentException ex)
        {
            return ex.Message;
        }

        if (ContentText != null && ContentText.Length > MaximumContentTextLength)
        {
            return $"The content text is limited to {MaximumContentTextLength} characters.";
        }

        if (!Enum.IsDefined(ContentEncoding))
        {
            return "Choose a supported text encoding.";
        }

        if (MinSizeBytes < 0 || MaxSizeBytes < 0)
        {
            return "File sizes cannot be negative.";
        }

        if (MinSizeBytes > MaxSizeBytes)
        {
            return "The minimum size is greater than the maximum size.";
        }

        if (DateFrom > DateTo)
        {
            return "The 'from' date is later than the 'to' date.";
        }

        if (MaxResults <= 0 || MaxDepth < 0 || MaxContentBytesPerFile <= 0 || MaxArchiveEntryBytes <= 0 ||
            MaxArchiveTotalBytes <= 0 || MaxArchiveEntries <= 0)
        {
            return "Search limits must be positive.";
        }

        return null;
    }
}

public sealed class AdvancedSearchResult
{
    public AdvancedSearchResult(
        string fullPath,
        string containerPath,
        string name,
        string archiveEntryPath,
        bool isDirectory,
        long size,
        DateTime? modified,
        FileAttributes? attributes,
        string matchSummary,
        DatabaseObjectInfo databaseTable = null)
    {
        DatabaseTable = databaseTable;
        FullPath = fullPath;
        ContainerPath = containerPath;
        Name = name;
        ArchiveEntryPath = archiveEntryPath;
        IsDirectory = isDirectory;
        Size = size;
        Modified = modified;
        Attributes = attributes;
        MatchSummary = matchSummary ?? string.Empty;
    }

    /// <summary>Local path, or "archive!/entry" for an archive match (display only).</summary>
    public string FullPath { get; }

    /// <summary>Containing directory for local items, or the archive file for entries.</summary>
    public string ContainerPath { get; }

    public string Name { get; }

    /// <summary>Entry key inside the archive; null for items on disk.</summary>
    public string ArchiveEntryPath { get; }

    public bool IsArchiveEntry => ArchiveEntryPath != null;

    /// <summary>The path that exists on disk: the item itself or its archive.</summary>
    public string LocalPath => IsArchiveEntry ? ContainerPath : FullPath;

    public bool IsDirectory { get; }

    public long Size { get; }

    public DateTime? Modified { get; }

    /// <summary>Null for archive entries when the format does not expose Windows-style attributes.</summary>
    public FileAttributes? Attributes { get; }

    /// <summary>First content hit (line or database column and preview) or empty.</summary>
    public string MatchSummary { get; }

    /// <summary>Matching SQLite table; the result path remains the database file on disk.</summary>
    public DatabaseObjectInfo DatabaseTable { get; }
}

public sealed class AdvancedSearchIssue
{
    public AdvancedSearchIssue(AdvancedSearchIssueSeverity severity, string path, string message)
    {
        Severity = severity;
        Path = path;
        Message = message;
    }

    public AdvancedSearchIssueSeverity Severity { get; }

    public string Path { get; }

    public string Message { get; }

    public override string ToString() => string.IsNullOrEmpty(Path) ? Message : $"{Path}: {Message}";
}

public sealed class AdvancedSearchProgress
{
    public AdvancedSearchProgress(string currentPath, long itemsExamined, int matches)
    {
        CurrentPath = currentPath;
        ItemsExamined = itemsExamined;
        Matches = matches;
    }

    public string CurrentPath { get; }

    public long ItemsExamined { get; }

    public int Matches { get; }
}

public sealed class AdvancedSearchSummary
{
    public const int MaxRecordedIssues = 1000;

    public long ItemsExamined { get; set; }

    public int Matches { get; set; }

    public long ArchivesSearched { get; set; }

    public long ArchiveEntriesExamined { get; set; }

    public long NestedArchivesNotSearched { get; set; }

    public long ReparsePointsSkipped { get; set; }

    public bool WasCancelled { get; set; }

    public bool ResultLimitReached { get; set; }

    /// <summary>Issues beyond <see cref="MaxRecordedIssues"/> are counted, not stored.</summary>
    public int IssuesNotRecorded { get; set; }

    public List<AdvancedSearchIssue> Issues { get; } = new();

    public bool IsComplete => !WasCancelled && !ResultLimitReached && IssuesNotRecorded == 0 &&
                              !Issues.Exists(i => i.Severity != AdvancedSearchIssueSeverity.Info);
}
