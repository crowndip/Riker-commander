using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace RikerCommander.ViewModels.Implementations.Dialogs;

public sealed record CustomViewModeDefinition(
    string Name,
    IReadOnlyList<string> Columns,
    string DirectoryMask = "");

/// <summary>
/// Persistence and matching for named custom panel modes. The third, optional field
/// extends the legacy name|columns format with a directory mask used for automatic mode switching.
/// </summary>
public static class CustomViewModeConfiguration
{
    private static readonly HashSet<string> AllowedColumns = new(
        new[] {"extension", "size", "date", "comment"}, StringComparer.OrdinalIgnoreCase);

    public const string Header =
        "# name|comma-separated columns|optional directory mask\n" +
        "# Allowed columns: extension,size,date,comment. Masks support * and ?; separate alternatives with semicolons.\n" +
        "# The first matching directory mask is applied automatically. Leave it empty for a manual-only mode.\n";

    public static IReadOnlyList<CustomViewModeDefinition> Load(string path) =>
        File.Exists(path) ? Parse(File.ReadLines(path)) : Array.Empty<CustomViewModeDefinition>();

    public static IReadOnlyList<CustomViewModeDefinition> Parse(IEnumerable<string> lines)
    {
        if (lines is null)
        {
            return Array.Empty<CustomViewModeDefinition>();
        }

        return lines
            .Where(line => !string.IsNullOrWhiteSpace(line) && !line.TrimStart().StartsWith('#'))
            .Select(line => line.Split('|', 3, StringSplitOptions.TrimEntries))
            .Where(parts => parts.Length >= 2 && !string.IsNullOrWhiteSpace(parts[0]))
            .Select(parts => new CustomViewModeDefinition(
                parts[0],
                ParseColumns(parts[1]),
                parts.Length == 3 ? parts[2] : string.Empty))
            .Where(mode => mode.Columns.Count > 0)
            .Take(100)
            .ToArray();
    }

    public static IReadOnlyList<string> ParseColumns(string value) =>
        (value ?? string.Empty)
        .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
        .Where(AllowedColumns.Contains)
        .Select(column => column.ToLowerInvariant())
        .Distinct(StringComparer.OrdinalIgnoreCase)
        .ToArray();

    public static CustomViewModeDefinition FindAutomaticMode(
        IEnumerable<CustomViewModeDefinition> modes,
        string directory)
    {
        if (modes is null || string.IsNullOrWhiteSpace(directory))
        {
            return null;
        }

        var normalized = NormalizePath(directory);
        return modes.FirstOrDefault(mode =>
            !string.IsNullOrWhiteSpace(mode.DirectoryMask) &&
            mode.DirectoryMask
                .Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Any(mask => WildcardMatches(NormalizePath(mask), normalized)));
    }

    public static void Save(string path, IEnumerable<CustomViewModeDefinition> modes)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        var normalized = (modes ?? Array.Empty<CustomViewModeDefinition>())
            .Select(mode => new CustomViewModeDefinition(
                mode.Name?.Trim(),
                mode.Columns?.Where(AllowedColumns.Contains)
                    .Select(column => column.ToLowerInvariant())
                    .Distinct(StringComparer.OrdinalIgnoreCase)
                    .ToArray() ?? Array.Empty<string>(),
                mode.DirectoryMask?.Trim() ?? string.Empty))
            .ToArray();
        Validate(normalized);

        var directory = Path.GetDirectoryName(path);
        if (!string.IsNullOrWhiteSpace(directory))
        {
            Directory.CreateDirectory(directory);
        }

        var contents = new StringBuilder(Header);
        foreach (var mode in normalized)
        {
            contents.Append(mode.Name).Append('|')
                .Append(string.Join(',', mode.Columns)).Append('|')
                .AppendLine(mode.DirectoryMask);
        }

        var temporary = path + ".tmp";
        File.WriteAllText(temporary, contents.ToString(), new UTF8Encoding(true));
        File.Move(temporary, path, true);
    }

    public static void Validate(IReadOnlyCollection<CustomViewModeDefinition> modes)
    {
        if (modes.Count > 100)
        {
            throw new InvalidDataException("At most 100 custom view modes are supported.");
        }

        var duplicate = modes.GroupBy(mode => mode.Name, StringComparer.OrdinalIgnoreCase)
            .FirstOrDefault(group => group.Count() > 1);
        if (duplicate is not null)
        {
            throw new InvalidDataException($"The view mode '{duplicate.Key}' is defined more than once.");
        }

        foreach (var mode in modes)
        {
            if (string.IsNullOrWhiteSpace(mode.Name))
            {
                throw new InvalidDataException("Every view mode requires a name.");
            }

            if (mode.Columns is null || mode.Columns.Count == 0)
            {
                throw new InvalidDataException($"View mode '{mode.Name}' must show at least one detail column.");
            }

            if (mode.Name.Contains('|') || mode.Name.Contains('\n') || mode.Name.Contains('\r') ||
                mode.DirectoryMask.Contains('|') || mode.DirectoryMask.Contains('\n') || mode.DirectoryMask.Contains('\r'))
            {
                throw new InvalidDataException("View mode names and directory masks cannot contain '|', CR, or LF.");
            }
        }
    }

    private static bool WildcardMatches(string wildcard, string value)
    {
        if (string.IsNullOrWhiteSpace(wildcard))
        {
            return false;
        }

        var expression = "^" + Regex.Escape(wildcard)
            .Replace(@"\*", ".*")
            .Replace(@"\?", ".") + "$";
        return Regex.IsMatch(value, expression,
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant,
            TimeSpan.FromMilliseconds(250));
    }

    private static string NormalizePath(string path) =>
        (path ?? string.Empty).Trim().Replace('\\', '/').TrimEnd('/');
}
