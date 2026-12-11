using System;
using System.Collections.Generic;
using System.IO;

namespace RikerCommander.Services.Abstractions.Operations;

/// <summary>
/// Guards clipboard pastes, which bypass the transfer dialog, against transfers onto themselves.
/// Paths are resolved physically so links, junctions, short names and case cannot disguise them.
/// </summary>
public static class ClipboardTransferValidator
{
    /// <exception cref="IOException">A source would be transferred onto itself or into its own subtree.</exception>
    /// <exception cref="InvalidOperationException">The destination directory is missing.</exception>
    public static void Validate(IReadOnlyList<string> sources, string destinationDirectory, bool isMove)
    {
        if (string.IsNullOrWhiteSpace(destinationDirectory))
        {
            throw new InvalidOperationException("The paste destination directory is unknown.");
        }

        var resolvedDestinationDirectory = PhysicalPath.Resolve(destinationDirectory);
        foreach (var source in sources)
        {
            var trimmed = Path.TrimEndingDirectorySeparator(source);
            var leaf = Path.GetFileName(trimmed);
            if (string.IsNullOrEmpty(leaf))
            {
                throw new IOException($"A filesystem root cannot be pasted: '{source}'.");
            }

            var isDirectory = Directory.Exists(source);
            if (!isDirectory && !File.Exists(source))
            {
                throw new FileNotFoundException($"The clipboard source no longer exists: '{source}'.", source);
            }

            var resolvedSource = PhysicalPath.Resolve(source);
            var target = Path.Combine(resolvedDestinationDirectory, leaf);
            if (PhysicalPath.AreSame(resolvedSource, target) ||
                (isDirectory && PhysicalPath.AreSame(resolvedSource, resolvedDestinationDirectory)) ||
                (isDirectory && PhysicalPath.IsInside(resolvedDestinationDirectory, resolvedSource)))
            {
                throw new IOException(
                    $"'{source}' cannot be pasted onto itself or into its own subfolder '{destinationDirectory}'.");
            }

            if (isMove && isDirectory && new DirectoryInfo(trimmed).LinkTarget is not null)
            {
                throw new IOException(
                    $"A link or junction cannot be moved by paste because its target would be copied and the link deleted: '{source}'.");
            }
        }
    }
}
