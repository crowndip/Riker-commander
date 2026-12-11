using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace RikerCommander.ViewModels.Implementations.Dialogs;

public sealed record InternalAssociationRule(string Pattern, string Executable);

/// <summary>
/// Reads and writes Total Commander-style internal association rules. The text format
/// remains intentionally portable and human-editable: wildcard|executable.
/// </summary>
public static class InternalAssociationConfiguration
{
    public const string Header =
        "# RikerCommander internal associations. One wildcard|executable entry per line.\n" +
        "# The selected file is passed as one safely quoted argument.\n" +
        "# Rules are evaluated from top to bottom; the first match wins.\n";

    public static IReadOnlyList<InternalAssociationRule> Load(string path) =>
        File.Exists(path) ? Parse(File.ReadLines(path)) : Array.Empty<InternalAssociationRule>();

    public static IReadOnlyList<InternalAssociationRule> Parse(IEnumerable<string> lines)
    {
        if (lines is null)
        {
            return Array.Empty<InternalAssociationRule>();
        }

        return lines
            .Where(line => !string.IsNullOrWhiteSpace(line) && !line.TrimStart().StartsWith('#'))
            .Select(line => line.Split('|', 2, StringSplitOptions.TrimEntries))
            .Where(parts => parts.Length == 2 &&
                            !string.IsNullOrWhiteSpace(parts[0]) &&
                            !string.IsNullOrWhiteSpace(parts[1]))
            .Select(parts => new InternalAssociationRule(parts[0], parts[1]))
            .Take(200)
            .ToArray();
    }

    public static void Save(string path, IEnumerable<InternalAssociationRule> rules)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        var normalized = (rules ?? Array.Empty<InternalAssociationRule>())
            .Select(rule => new InternalAssociationRule(rule.Pattern?.Trim(), rule.Executable?.Trim()))
            .ToArray();
        Validate(normalized);

        var directory = Path.GetDirectoryName(path);
        if (!string.IsNullOrWhiteSpace(directory))
        {
            Directory.CreateDirectory(directory);
        }

        var contents = new StringBuilder(Header);
        foreach (var rule in normalized)
        {
            contents.Append(rule.Pattern).Append('|').AppendLine(rule.Executable);
        }

        var temporary = path + ".tmp";
        File.WriteAllText(temporary, contents.ToString(), new UTF8Encoding(true));
        File.Move(temporary, path, true);
    }

    public static void Validate(IReadOnlyCollection<InternalAssociationRule> rules)
    {
        if (rules.Count > 200)
        {
            throw new InvalidDataException("At most 200 internal association rules are supported.");
        }

        var duplicate = rules
            .GroupBy(rule => rule.Pattern, StringComparer.OrdinalIgnoreCase)
            .FirstOrDefault(group => group.Count() > 1);
        if (duplicate is not null)
        {
            throw new InvalidDataException($"The wildcard '{duplicate.Key}' is defined more than once.");
        }

        foreach (var rule in rules)
        {
            if (string.IsNullOrWhiteSpace(rule.Pattern) || string.IsNullOrWhiteSpace(rule.Executable))
            {
                throw new InvalidDataException("Every rule requires both a wildcard and an executable.");
            }

            if (rule.Pattern.Contains('|') || rule.Pattern.Contains('\n') || rule.Pattern.Contains('\r') ||
                rule.Executable.Contains('|') || rule.Executable.Contains('\n') || rule.Executable.Contains('\r'))
            {
                throw new InvalidDataException("Wildcards and executable paths cannot contain '|', CR, or LF.");
            }
        }
    }
}
