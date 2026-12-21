using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text.RegularExpressions;

namespace RikerCommander.ViewModels.Implementations.Dialogs;

public static class DirectorySynchronizationPlanner
{
    public static IReadOnlyList<DirectorySynchronizationItem> Build(
        string leftRoot,
        string rightRoot,
        DirectorySynchronizationMode mode,
        string includeMasks,
        string excludeMasks,
        double timestampToleranceSeconds,
        bool propagateDeletions,
        bool compareFileContents = false)
    {
        if (string.IsNullOrWhiteSpace(leftRoot) || !Directory.Exists(leftRoot))
        {
            throw new DirectoryNotFoundException(leftRoot);
        }
        if (string.IsNullOrWhiteSpace(rightRoot) || !Directory.Exists(rightRoot))
        {
            throw new DirectoryNotFoundException(rightRoot);
        }
        if (timestampToleranceSeconds < 0 || timestampToleranceSeconds > 86400)
        {
            throw new ArgumentOutOfRangeException(nameof(timestampToleranceSeconds));
        }

        var include = CompileMasks(includeMasks, "*");
        var exclude = CompileMasks(excludeMasks, string.Empty);
        var left = Snapshot(leftRoot, include, exclude, compareFileContents);
        var right = Snapshot(rightRoot, include, exclude, compareFileContents);
        return left.Keys.Concat(right.Keys)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(path => path, StringComparer.OrdinalIgnoreCase)
            .Select(path => BuildItem(path, left, right, mode, timestampToleranceSeconds, propagateDeletions,
                compareFileContents))
            .ToArray();
    }

    private static DirectorySynchronizationItem BuildItem(
        string relativePath,
        IReadOnlyDictionary<string, FileSnapshot> left,
        IReadOnlyDictionary<string, FileSnapshot> right,
        DirectorySynchronizationMode mode,
        double tolerance,
        bool propagateDeletions,
        bool compareFileContents)
    {
        var hasLeft = left.TryGetValue(relativePath, out var leftFile);
        var hasRight = right.TryGetValue(relativePath, out var rightFile);
        if (!hasLeft)
        {
            var action = mode switch
            {
                DirectorySynchronizationMode.RightToLeft or DirectorySynchronizationMode.NewerWins =>
                    DirectorySynchronizationAction.CopyRightToLeft,
                DirectorySynchronizationMode.LeftToRight when propagateDeletions => DirectorySynchronizationAction.DeleteRight,
                _ => DirectorySynchronizationAction.None
            };
            return new DirectorySynchronizationItem(relativePath, "—", Describe(rightFile), action);
        }

        if (!hasRight)
        {
            var action = mode switch
            {
                DirectorySynchronizationMode.LeftToRight or DirectorySynchronizationMode.NewerWins =>
                    DirectorySynchronizationAction.CopyLeftToRight,
                DirectorySynchronizationMode.RightToLeft when propagateDeletions => DirectorySynchronizationAction.DeleteLeft,
                _ => DirectorySynchronizationAction.None
            };
            return new DirectorySynchronizationItem(relativePath, Describe(leftFile), "—", action);
        }

        if (leftFile.Length == rightFile.Length &&
            (compareFileContents
                ? string.Equals(leftFile.ContentHash, rightFile.ContentHash, StringComparison.Ordinal)
                : Math.Abs((leftFile.LastWriteUtc - rightFile.LastWriteUtc).TotalSeconds) <= tolerance))
        {
            return new DirectorySynchronizationItem(relativePath, Describe(leftFile), Describe(rightFile),
                DirectorySynchronizationAction.None);
        }

        var differentAction = mode switch
        {
            DirectorySynchronizationMode.LeftToRight => DirectorySynchronizationAction.CopyLeftToRight,
            DirectorySynchronizationMode.RightToLeft => DirectorySynchronizationAction.CopyRightToLeft,
            DirectorySynchronizationMode.NewerWins when leftFile.LastWriteUtc > rightFile.LastWriteUtc.AddSeconds(tolerance) =>
                DirectorySynchronizationAction.CopyLeftToRight,
            DirectorySynchronizationMode.NewerWins when rightFile.LastWriteUtc > leftFile.LastWriteUtc.AddSeconds(tolerance) =>
                DirectorySynchronizationAction.CopyRightToLeft,
            DirectorySynchronizationMode.NewerWins => DirectorySynchronizationAction.Conflict,
            _ => DirectorySynchronizationAction.None
        };
        return new DirectorySynchronizationItem(relativePath, Describe(leftFile), Describe(rightFile), differentAction);
    }

    private static Dictionary<string, FileSnapshot> Snapshot(
        string root,
        IReadOnlyList<Regex> include,
        IReadOnlyList<Regex> exclude,
        bool compareFileContents)
    {
        var result = new Dictionary<string, FileSnapshot>(StringComparer.OrdinalIgnoreCase);
        var pending = new Stack<string>();
        pending.Push(Path.GetFullPath(root));
        while (pending.Count > 0)
        {
            var current = pending.Pop();
            try
            {
                foreach (var directory in Directory.EnumerateDirectories(current))
                {
                    if ((File.GetAttributes(directory) & FileAttributes.ReparsePoint) == 0)
                    {
                        pending.Push(directory);
                    }
                }

                foreach (var path in Directory.EnumerateFiles(current))
                {
                    if ((File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0)
                    {
                        continue;
                    }

                    var relative = Path.GetRelativePath(root, path);
                    if (!Matches(include, relative) || Matches(exclude, relative))
                    {
                        continue;
                    }

                    var info = new FileInfo(path);
                    var contentHash = compareFileContents ? GetContentHash(path) : null;
                    result[relative] = new FileSnapshot(info.Length, info.LastWriteTimeUtc, contentHash);
                }
            }
            catch (UnauthorizedAccessException)
            {
                // Keep the accessible portion of the preview, matching file-manager enumeration behavior.
            }
            catch (IOException)
            {
                // A disappearing or locked subtree is omitted from this preview and will be rescanned on refresh.
            }
        }

        return result;
    }

    private static IReadOnlyList<Regex> CompileMasks(string masks, string fallback)
    {
        var value = string.IsNullOrWhiteSpace(masks) ? fallback : masks;
        if (string.IsNullOrWhiteSpace(value))
        {
            return Array.Empty<Regex>();
        }

        return value.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(mask => mask == "*.*" ? "*" : mask)
            .Select(mask => new Regex("^" + Regex.Escape(mask).Replace(@"\*", ".*").Replace(@"\?", ".") + "$",
                RegexOptions.IgnoreCase | RegexOptions.CultureInvariant))
            .ToArray();
    }

    private static bool Matches(IReadOnlyList<Regex> masks, string relativePath)
    {
        if (masks.Count == 0)
        {
            return false;
        }

        var normalized = relativePath.Replace(Path.DirectorySeparatorChar, '/');
        var fileName = Path.GetFileName(relativePath);
        return masks.Any(mask => mask.IsMatch(normalized) || mask.IsMatch(fileName));
    }

    private static string GetContentHash(string path)
    {
        using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read,
            1024 * 1024, FileOptions.SequentialScan);
        return Convert.ToHexString(SHA256.HashData(stream));
    }

    private static string Describe(FileSnapshot snapshot) =>
        snapshot is null ? "—" : $"{snapshot.Length:N0} B · {snapshot.LastWriteUtc:u}";

    private sealed record FileSnapshot(long Length, DateTime LastWriteUtc, string ContentHash);
}
