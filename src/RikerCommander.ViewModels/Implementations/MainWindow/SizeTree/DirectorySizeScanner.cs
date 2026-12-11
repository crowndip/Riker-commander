using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Security;
using System.Threading;
using System.Threading.Tasks;

namespace RikerCommander.ViewModels.Implementations.MainWindow.SizeTree;

public readonly record struct SizeScanProgress(long Files, long Folders, long Bytes, long InaccessibleFolders, string CurrentPath);

/// <summary>
/// Recursively measures folder sizes. Folders that cannot be read are silently skipped (and counted),
/// and directory reparse points (junctions, symbolic links) are not followed to avoid double counting and cycles.
/// </summary>
public static class DirectorySizeScanner
{
    private const int ParallelDepth = 2;
    private const int ProgressIntervalMilliseconds = 200;

    private static readonly EnumerationOptions EnumerationOptions = new()
    {
        IgnoreInaccessible = true,
        RecurseSubdirectories = false,
        ReturnSpecialDirectories = false,
        AttributesToSkip = 0
    };

    public static Task<SizeTreeNodeViewModel> ScanAsync(
        string rootPath, IProgress<SizeScanProgress> progress, CancellationToken cancellationToken) =>
        Task.Run(() => Scan(rootPath, progress, cancellationToken), cancellationToken);

    public static SizeTreeNodeViewModel Scan(
        string rootPath, IProgress<SizeScanProgress> progress, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(rootPath))
        {
            throw new ArgumentException("A folder must be specified.", nameof(rootPath));
        }

        var state = new ScanState(progress, cancellationToken);
        var fullPath = Path.GetFullPath(rootPath);
        var root = ScanDirectory(new DirectoryInfo(fullPath), GetDisplayName(fullPath), 0, state);
        root.Percent = 100;
        state.Report(fullPath, force: true);
        return root;
    }

    private static SizeTreeNodeViewModel ScanDirectory(DirectoryInfo directory, string name, int depth, ScanState state)
    {
        state.CancellationToken.ThrowIfCancellationRequested();
        var node = new SizeTreeNodeViewModel(name, directory.FullName);
        var subdirectories = new List<DirectoryInfo>();
        long filesSize = 0;
        long fileCount = 0;
        try
        {
            foreach (var entry in directory.EnumerateFileSystemInfos("*", EnumerationOptions))
            {
                if (entry is FileInfo file)
                {
                    try
                    {
                        filesSize += file.Length;
                        fileCount++;
                    }
                    catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
                    {
                        // The file disappeared or cannot be inspected; skip it.
                    }
                }
                else if (entry is DirectoryInfo subdirectory &&
                         (subdirectory.Attributes & FileAttributes.ReparsePoint) == 0)
                {
                    subdirectories.Add(subdirectory);
                }
            }
        }
        catch (Exception exception) when (exception is UnauthorizedAccessException or SecurityException or IOException)
        {
            node.IsAccessDenied = true;
            Interlocked.Increment(ref state.InaccessibleFolders);
        }

        Interlocked.Add(ref state.Files, fileCount);
        Interlocked.Add(ref state.Bytes, filesSize);
        Interlocked.Increment(ref state.Folders);
        state.Report(directory.FullName, force: false);

        var children = new SizeTreeNodeViewModel[subdirectories.Count];
        if (depth < ParallelDepth && subdirectories.Count > 1)
        {
            var options = new ParallelOptions
            {
                CancellationToken = state.CancellationToken,
                MaxDegreeOfParallelism = Math.Clamp(Environment.ProcessorCount, 2, 8)
            };
            Parallel.For(0, subdirectories.Count, options,
                index => children[index] = ScanDirectory(subdirectories[index], subdirectories[index].Name, depth + 1, state));
        }
        else
        {
            for (var index = 0; index < subdirectories.Count; index++)
            {
                children[index] = ScanDirectory(subdirectories[index], subdirectories[index].Name, depth + 1, state);
            }
        }

        long size = filesSize;
        long totalFiles = fileCount;
        long totalFolders = children.Length;
        foreach (var child in children)
        {
            size += child.Size;
            totalFiles += child.FileCount;
            totalFolders += child.FolderCount;
        }

        var ordered = new List<SizeTreeNodeViewModel>(children);
        if (fileCount > 0 && children.Length > 0)
        {
            var filesEntry = new SizeTreeNodeViewModel(string.Empty, directory.FullName, isFilesEntry: true)
            {
                Size = filesSize,
                FileCount = fileCount
            };
            filesEntry.RenameFilesEntry(fileCount);
            ordered.Add(filesEntry);
        }

        foreach (var child in ordered
                     .OrderByDescending(child => child.Size)
                     .ThenBy(child => child.IsFilesEntry)
                     .ThenBy(child => child.Name, StringComparer.CurrentCultureIgnoreCase))
        {
            child.Parent = node;
            child.Percent = size > 0 ? Math.Round(child.Size * 100.0 / size, 1) : 0;
            node.Children.Add(child);
        }

        node.Size = size;
        node.FileCount = totalFiles;
        node.FolderCount = totalFolders;
        return node;
    }

    private static string GetDisplayName(string fullPath)
    {
        var trimmed = Path.TrimEndingDirectorySeparator(fullPath);
        var name = Path.GetFileName(trimmed);
        return string.IsNullOrEmpty(name) ? fullPath : name;
    }

    private sealed class ScanState(IProgress<SizeScanProgress> progress, CancellationToken cancellationToken)
    {
        private readonly Stopwatch _stopwatch = Stopwatch.StartNew();
        private long _lastReport = -ProgressIntervalMilliseconds;

        public long Files;
        public long Folders;
        public long Bytes;
        public long InaccessibleFolders;

        public CancellationToken CancellationToken { get; } = cancellationToken;

        public void Report(string currentPath, bool force)
        {
            if (progress is null)
            {
                return;
            }

            var now = _stopwatch.ElapsedMilliseconds;
            var last = Interlocked.Read(ref _lastReport);
            if (!force && (now - last < ProgressIntervalMilliseconds ||
                           Interlocked.CompareExchange(ref _lastReport, now, last) != last))
            {
                return;
            }

            progress.Report(new SizeScanProgress(
                Interlocked.Read(ref Files), Interlocked.Read(ref Folders), Interlocked.Read(ref Bytes),
                Interlocked.Read(ref InaccessibleFolders), currentPath));
        }
    }
}
