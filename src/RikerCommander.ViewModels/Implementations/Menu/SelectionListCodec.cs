using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace RikerCommander.ViewModels.Implementations.Menu;

/// <summary>
/// Reads and writes portable, line-oriented selection files. Each saved line is
/// an absolute path. Loading also accepts file names and relative paths, resolved
/// against the active panel directory, so hand-edited Total Commander-style lists
/// remain useful.
/// </summary>
public static class SelectionListCodec
{
    public static string Serialize(IEnumerable<string> paths)
    {
        ArgumentNullException.ThrowIfNull(paths);

        return string.Join(Environment.NewLine, paths
            .Where(path => !string.IsNullOrWhiteSpace(path))
            .Select(Path.GetFullPath)
            .Distinct(StringComparer.OrdinalIgnoreCase));
    }

    public static IReadOnlySet<string> Parse(string serialized, string baseDirectory)
    {
        var result = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        if (string.IsNullOrWhiteSpace(serialized))
        {
            return result;
        }

        var root = string.IsNullOrWhiteSpace(baseDirectory)
            ? Environment.CurrentDirectory
            : Path.GetFullPath(baseDirectory);
        foreach (var rawLine in serialized.Split(new[] {"\r\n", "\n", "\r"}, StringSplitOptions.None))
        {
            var line = rawLine.Trim().TrimStart('\uFEFF').Trim('"');
            if (string.IsNullOrWhiteSpace(line))
            {
                continue;
            }

            var candidate = Path.IsPathFullyQualified(line) ? line : Path.Combine(root, line);
            result.Add(Path.GetFullPath(candidate));
        }

        return result;
    }
}