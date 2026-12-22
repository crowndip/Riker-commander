using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security;
using System.Security.Cryptography;
using System.Threading;

namespace RikerCommander.ViewModels.Implementations.Dialogs;

/// <summary>
/// Pure, review-first duplicate detection. Files are grouped progressively -
/// first by size, then by a cheap partial hash, then by a full cryptographic
/// hash - so expensive whole-file hashing only runs on files that are already
/// strong duplicate candidates. Nothing here deletes or modifies any file.
/// </summary>
public static class DuplicateFinderPlanner
{
    public const int PartialHashBytes = 64 * 1024;

    public static IReadOnlyList<DuplicateFinderGroup> Build(
        IReadOnlyList<string> files,
        long minimumSizeBytes = 1,
        bool verifyByteForByte = false,
        CancellationToken cancellationToken = default)
    {
        if (files is null)
        {
            throw new ArgumentNullException(nameof(files));
        }
        if (minimumSizeBytes < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(minimumSizeBytes));
        }

        var bySize = new Dictionary<long, List<string>>();
        var comparer = OperatingSystem.IsWindows() ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal;
        var seen = new HashSet<string>(comparer);
        foreach (var file in files)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var fullPath = Path.GetFullPath(file);
            if (!seen.Add(fullPath))
            {
                continue;
            }

            long length;
            try
            {
                length = new FileInfo(fullPath).Length;
            }
            catch (Exception exception) when (IsRecoverable(exception))
            {
                continue;
            }

            if (length < minimumSizeBytes)
            {
                continue;
            }

            if (!bySize.TryGetValue(length, out var sizeGroup))
            {
                sizeGroup = new List<string>();
                bySize[length] = sizeGroup;
            }

            sizeGroup.Add(fullPath);
        }

        var groups = new List<DuplicateFinderGroup>();
        foreach (var (size, candidates) in bySize)
        {
            if (candidates.Count < 2)
            {
                continue;
            }

            cancellationToken.ThrowIfCancellationRequested();
            foreach (var partialGroup in GroupBy(candidates, path => TryHash(path, cancellationToken, partial: true)))
            {
                if (partialGroup.Count < 2)
                {
                    continue;
                }

                foreach (var fullGroup in GroupBy(partialGroup, path => TryHash(path, cancellationToken, partial: false)))
                {
                    if (fullGroup.Count < 2)
                    {
                        continue;
                    }

                    var hash = ComputeHash(fullGroup[0], cancellationToken, partial: false);
                    var confirmedGroups = verifyByteForByte
                        ? SplitByByteEquality(fullGroup, cancellationToken)
                        : Enumerable.Repeat((IReadOnlyList<string>) fullGroup, 1);
                    foreach (var confirmedGroup in confirmedGroups)
                    {
                        if (confirmedGroup.Count < 2)
                        {
                            continue;
                        }

                        var entries = confirmedGroup
                            .OrderBy(path => path, comparer)
                            .Select(path => new DuplicateFinderEntry(path, GetLastWriteTimeUtc(path)))
                            .ToArray();
                        groups.Add(new DuplicateFinderGroup(hash, size, entries));
                    }
                }
            }
        }

        return groups
            .OrderByDescending(group => group.SizeBytes * (group.Entries.Count - 1))
            .ThenBy(group => group.Entries[0].Path, comparer)
            .ToArray();
    }

    /// <summary>
    /// A SHA-256 match is already an overwhelming guarantee of byte equality,
    /// but Total Commander's "compare by content" option gives a belt-and-braces
    /// confirmation. Splits a hash-equal set into subsets that are provably
    /// byte-for-byte identical to the first member, so a (vanishingly unlikely)
    /// hash collision or read inconsistency never produces a false duplicate.
    /// </summary>
    private static IEnumerable<IReadOnlyList<string>> SplitByByteEquality(
        IReadOnlyList<string> candidates,
        CancellationToken cancellationToken)
    {
        var remaining = new List<string>(candidates);
        while (remaining.Count > 0)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var reference = remaining[0];
            var matched = new List<string> {reference};
            var unmatched = new List<string>();
            for (var index = 1; index < remaining.Count; index++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (TryFilesAreByteEqual(reference, remaining[index], cancellationToken))
                {
                    matched.Add(remaining[index]);
                }
                else
                {
                    unmatched.Add(remaining[index]);
                }
            }

            yield return matched;
            remaining = unmatched;
        }
    }

    private static bool TryFilesAreByteEqual(string left, string right, CancellationToken cancellationToken)
    {
        try
        {
            using var leftStream = File.OpenRead(left);
            using var rightStream = File.OpenRead(right);
            if (leftStream.Length != rightStream.Length)
            {
                return false;
            }

            const int bufferSize = 1024 * 1024;
            var leftBuffer = new byte[bufferSize];
            var rightBuffer = new byte[bufferSize];
            int leftRead;
            do
            {
                cancellationToken.ThrowIfCancellationRequested();
                leftRead = ReadFully(leftStream, leftBuffer);
                var rightRead = ReadFully(rightStream, rightBuffer);
                if (leftRead != rightRead ||
                    !leftBuffer.AsSpan(0, leftRead).SequenceEqual(rightBuffer.AsSpan(0, rightRead)))
                {
                    return false;
                }
            } while (leftRead > 0);

            return true;
        }
        catch (Exception exception) when (IsRecoverable(exception))
        {
            return false;
        }
    }

    private static int ReadFully(Stream stream, byte[] buffer)
    {
        var totalRead = 0;
        while (totalRead < buffer.Length)
        {
            var read = stream.Read(buffer, totalRead, buffer.Length - totalRead);
            if (read == 0)
            {
                break;
            }
            totalRead += read;
        }

        return totalRead;
    }

    private static IEnumerable<List<string>> GroupBy(
        IReadOnlyList<string> paths,
        Func<string, string> selector)
    {
        var groups = new Dictionary<string, List<string>>(StringComparer.Ordinal);
        foreach (var path in paths)
        {
            var key = selector(path);
            if (key is null)
            {
                continue;
            }

            if (!groups.TryGetValue(key, out var group))
            {
                group = new List<string>();
                groups[key] = group;
            }

            group.Add(path);
        }

        return groups.Values;
    }

    private static string TryHash(string path, CancellationToken cancellationToken, bool partial)
    {
        try
        {
            return ComputeHash(path, cancellationToken, partial);
        }
        catch (Exception exception) when (IsRecoverable(exception))
        {
            return null;
        }
    }

    private static string ComputeHash(string path, CancellationToken cancellationToken, bool partial)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using var stream = File.OpenRead(path);
        using var sha256 = SHA256.Create();
        if (!partial)
        {
            return Convert.ToHexString(sha256.ComputeHash(stream));
        }

        var buffer = new byte[(int) Math.Min(PartialHashBytes, stream.Length)];
        var totalRead = 0;
        while (totalRead < buffer.Length)
        {
            var read = stream.Read(buffer, totalRead, buffer.Length - totalRead);
            if (read == 0)
            {
                break;
            }
            totalRead += read;
        }

        return Convert.ToHexString(sha256.ComputeHash(buffer, 0, totalRead));
    }

    private static DateTime GetLastWriteTimeUtc(string path)
    {
        try
        {
            return File.GetLastWriteTimeUtc(path);
        }
        catch (Exception exception) when (IsRecoverable(exception))
        {
            return DateTime.MinValue;
        }
    }

    private static bool IsRecoverable(Exception exception) =>
        exception is UnauthorizedAccessException or IOException or SecurityException or NotSupportedException;
}

public sealed record DuplicateFinderEntry(string Path, DateTime LastWriteTimeUtc);

public sealed record DuplicateFinderGroup(
    string Hash,
    long SizeBytes,
    IReadOnlyList<DuplicateFinderEntry> Entries)
{
    public long ReclaimableBytes => SizeBytes * Math.Max(0, Entries.Count - 1);
}
