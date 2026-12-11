using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace RikerCommander.ViewModels.Implementations.Menu;

/// <summary>
/// Bounded, link-safe filesystem analysis used by Total Commander-style menu commands.
/// Reparse points/symbolic links are reported as skipped instead of being traversed, which
/// prevents cycles and keeps an occupied-space calculation inside the selected tree.
/// </summary>
public static class FileSystemAnalysis
{
    public const int DefaultMaximumEntries = 1_000_000;
    public const int DefaultMaximumDirectories = 20_000;

    public static FileSystemScanResult CalculateSize(
        string path,
        int maximumEntries = DefaultMaximumEntries)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            throw new ArgumentException("A filesystem path is required.", nameof(path));
        }
        if (maximumEntries <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(maximumEntries));
        }

        var fullPath = Path.GetFullPath(path);
        if (File.Exists(fullPath))
        {
            try
            {
                var file = new FileInfo(fullPath);
                return new FileSystemScanResult(fullPath, file.Length, 1, 0, 0, false);
            }
            catch (Exception exception) when (IsRecoverableFileSystemException(exception))
            {
                return new FileSystemScanResult(fullPath, 0, 0, 0, 1, false);
            }
        }
        if (!Directory.Exists(fullPath))
        {
            return new FileSystemScanResult(fullPath, 0, 0, 0, 1, false);
        }

        long bytes = 0;
        var files = 0;
        var directories = 0;
        var skipped = 0;
        var visited = 0;
        var truncated = false;
        var pending = new Stack<string>();
        pending.Push(fullPath);

        while (pending.Count > 0)
        {
            if (visited >= maximumEntries)
            {
                truncated = true;
                break;
            }

            var directory = pending.Pop();
            directories++;
            IEnumerable<string> entries;
            try
            {
                entries = Directory.EnumerateFileSystemEntries(directory).ToArray();
            }
            catch (Exception exception) when (IsRecoverableFileSystemException(exception))
            {
                skipped++;
                continue;
            }

            foreach (var entry in entries)
            {
                if (visited++ >= maximumEntries)
                {
                    truncated = true;
                    break;
                }

                try
                {
                    var attributes = File.GetAttributes(entry);
                    if ((attributes & FileAttributes.ReparsePoint) != 0)
                    {
                        skipped++;
                        continue;
                    }
                    if ((attributes & FileAttributes.Directory) != 0)
                    {
                        pending.Push(entry);
                        continue;
                    }

                    bytes = AddWithoutOverflow(bytes, new FileInfo(entry).Length);
                    files++;
                }
                catch (Exception exception) when (IsRecoverableFileSystemException(exception))
                {
                    skipped++;
                }
            }

            if (truncated)
            {
                break;
            }
        }

        return new FileSystemScanResult(fullPath, bytes, files, directories, skipped, truncated);
    }

    public static DirectoryTreeScanResult BuildDirectoryTree(
        string root,
        int maximumDirectories = DefaultMaximumDirectories)
    {
        if (string.IsNullOrWhiteSpace(root))
        {
            throw new ArgumentException("A root directory is required.", nameof(root));
        }
        if (maximumDirectories <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(maximumDirectories));
        }

        var fullRoot = Path.GetFullPath(root);
        if (!Directory.Exists(fullRoot))
        {
            return new DirectoryTreeScanResult(Array.Empty<DirectoryTreeEntry>(), 1, false);
        }

        var entries = new List<DirectoryTreeEntry>();
        var pending = new Stack<(string Path, int Depth)>();
        pending.Push((fullRoot, 0));
        var skipped = 0;
        var truncated = false;

        while (pending.Count > 0)
        {
            var current = pending.Pop();
            if (entries.Count >= maximumDirectories)
            {
                truncated = true;
                break;
            }

            entries.Add(new DirectoryTreeEntry(
                entries.Count,
                current.Path,
                current.Depth == 0 ? fullRoot : Path.GetFileName(current.Path),
                current.Depth));

            string[] children;
            try
            {
                children = Directory.EnumerateDirectories(current.Path)
                    .OrderBy(path => Path.GetFileName(path), StringComparer.OrdinalIgnoreCase)
                    .ToArray();
            }
            catch (Exception exception) when (IsRecoverableFileSystemException(exception))
            {
                skipped++;
                continue;
            }

            // Push in reverse so the stack emits the alphabetically first child first.
            for (var index = children.Length - 1; index >= 0; index--)
            {
                var child = children[index];
                try
                {
                    if ((File.GetAttributes(child) & FileAttributes.ReparsePoint) != 0)
                    {
                        skipped++;
                        continue;
                    }
                }
                catch (Exception exception) when (IsRecoverableFileSystemException(exception))
                {
                    skipped++;
                    continue;
                }

                pending.Push((child, current.Depth + 1));
            }
        }

        return new DirectoryTreeScanResult(entries, skipped, truncated);
    }

    private static long AddWithoutOverflow(long left, long right) =>
        left > long.MaxValue - right ? long.MaxValue : left + right;

    private static bool IsRecoverableFileSystemException(Exception exception) =>
        exception is UnauthorizedAccessException or IOException or System.Security.SecurityException or NotSupportedException;
}

public sealed record FileSystemScanResult(
    string Path,
    long Bytes,
    int FileCount,
    int DirectoryCount,
    int SkippedEntries,
    bool IsTruncated);

public sealed record DirectoryTreeEntry(int Index, string Path, string Name, int Depth = 0);

public sealed record DirectoryTreeScanResult(
    IReadOnlyList<DirectoryTreeEntry> Entries,
    int SkippedDirectories,
    bool IsTruncated);
