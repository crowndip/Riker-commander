using System;
using System.IO;

namespace RikerCommander.Services.Abstractions.Operations;

/// <summary>
/// Resolves a path to the physical location it addresses so that aliases (links, junctions,
/// 8.3 short names and case differences) cannot disguise a transfer onto itself.
/// </summary>
public static class PhysicalPath
{
    private const int MaximumLinkDepth = 32;

    public static StringComparison Comparison =>
        OperatingSystem.IsWindows() || OperatingSystem.IsMacOS()
            ? StringComparison.OrdinalIgnoreCase
            : StringComparison.Ordinal;

    public static StringComparer Comparer =>
        OperatingSystem.IsWindows() || OperatingSystem.IsMacOS()
            ? StringComparer.OrdinalIgnoreCase
            : StringComparer.Ordinal;

    /// <summary>
    /// Returns the absolute path with every existing component resolved through links and
    /// normalised to its on-disk spelling. Components that do not exist are kept verbatim.
    /// Link cycles and unreadable links surface as <see cref="IOException"/>.
    /// </summary>
    public static string Resolve(string path) => Resolve(path, 0);

    public static bool AreSame(string first, string second) =>
        string.Equals(Resolve(first), Resolve(second), Comparison);

    public static bool IsInside(string path, string directory)
    {
        var resolvedPath = Resolve(path);
        var resolvedDirectory = Path.TrimEndingDirectorySeparator(Resolve(directory));
        return resolvedPath.StartsWith(resolvedDirectory + Path.DirectorySeparatorChar, Comparison);
    }

    /// <summary>
    /// True when only the letter case of the name changes within the same physical folder,
    /// and the destination is absent or aliases the source rather than a distinct existing item.
    /// </summary>
    public static bool IsCaseOnlyRename(string source, string destination)
    {
        var sourceFull = Path.TrimEndingDirectorySeparator(Path.GetFullPath(source));
        var destinationFull = Path.TrimEndingDirectorySeparator(Path.GetFullPath(destination));
        var sourceName = Path.GetFileName(sourceFull);
        var destinationName = Path.GetFileName(destinationFull);
        if (string.IsNullOrEmpty(sourceName) || string.IsNullOrEmpty(destinationName) ||
            string.Equals(sourceName, destinationName, StringComparison.Ordinal) ||
            !string.Equals(sourceName, destinationName, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        var sourceParent = Path.GetDirectoryName(sourceFull);
        var destinationParent = Path.GetDirectoryName(destinationFull);
        return sourceParent is not null && destinationParent is not null &&
               AreSame(sourceParent, destinationParent) &&
               (AreSame(sourceFull, destinationFull) ||
                !File.Exists(destinationFull) && !Directory.Exists(destinationFull));
    }

    private static string Resolve(string path, int depth)
    {
        if (depth > MaximumLinkDepth)
        {
            throw new IOException($"Too many levels of links while resolving '{path}'.");
        }

        var full = Path.GetFullPath(path);
        var root = Path.GetPathRoot(full) ?? string.Empty;
        var current = root;
        var remainder = full[root.Length..].Split(
            new[] {Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar},
            StringSplitOptions.RemoveEmptyEntries);

        for (var index = 0; index < remainder.Length; index++)
        {
            var candidate = Path.Combine(current, remainder[index]);
            FileSystemInfo info = Directory.Exists(candidate)
                ? new DirectoryInfo(candidate)
                : File.Exists(candidate) ? new FileInfo(candidate) : null;
            if (info is null)
            {
                return Path.Combine(current, Path.Combine(remainder[index..]));
            }

            var target = info.LinkTarget is null ? null : info.ResolveLinkTarget(true);
            if (target is not null)
            {
                var resolvedTarget = Resolve(target.FullName, depth + 1);
                current = resolvedTarget;
                continue;
            }

            current = Path.Combine(current, GetOnDiskName(current, remainder[index]));
        }

        return current;
    }

    private static string GetOnDiskName(string parent, string name)
    {
        if (OperatingSystem.IsLinux() || string.IsNullOrEmpty(parent))
        {
            return name;
        }

        try
        {
            // The legacy search overload uses Win32 matching, which also resolves 8.3 aliases.
            foreach (var entry in Directory.EnumerateFileSystemEntries(parent, name))
            {
                return Path.GetFileName(entry);
            }
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ArgumentException)
        {
            // An unreadable parent keeps the spelling that was supplied.
        }

        return name;
    }
}
