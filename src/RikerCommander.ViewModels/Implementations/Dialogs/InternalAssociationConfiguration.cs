using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace RikerCommander.ViewModels.Implementations.Dialogs;

public sealed record InternalAssociationRule(string Pattern, string Executable, string Arguments = "");

/// <summary>
/// Reads and writes ordered internal association rules in a portable, human-editable format.
/// </summary>
public static class InternalAssociationConfiguration
{
    public const string Header =
        "# RikerCommander internal associations. One wildcard|executable[|arguments] entry per line.\n" +
        "# Arguments are separated by ';' and support {file}, {name}, and {directory}.\n" +
        "# Executable and arguments support %commander_path% and %commander_drive%.\n" +
        "# With no arguments configured, the selected file is passed as the only argument.\n" +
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
            .Select(line => line.Split('|', 3, StringSplitOptions.TrimEntries))
            .Where(parts => parts.Length >= 2 &&
                            !string.IsNullOrWhiteSpace(parts[0]) &&
                            !string.IsNullOrWhiteSpace(parts[1]))
            .Select(parts => new InternalAssociationRule(
                parts[0], parts[1], parts.Length == 3 ? parts[2] : string.Empty))
            .Take(200)
            .ToArray();
    }

    public static void Save(string path, IEnumerable<InternalAssociationRule> rules)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        var normalized = (rules ?? Array.Empty<InternalAssociationRule>())
            .Select(rule => new InternalAssociationRule(
                rule.Pattern?.Trim(), rule.Executable?.Trim(), rule.Arguments?.Trim() ?? string.Empty))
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
            contents.Append(rule.Pattern).Append('|').Append(rule.Executable);
            if (!string.IsNullOrWhiteSpace(rule.Arguments))
            {
                contents.Append('|').Append(rule.Arguments);
            }
            contents.AppendLine();
        }

        var temporary = path + ".tmp";
        File.WriteAllText(temporary, contents.ToString(), new UTF8Encoding(true));
        File.Move(temporary, path, true);
    }

    public static IReadOnlyList<string> BuildArguments(
        InternalAssociationRule rule,
        string filePath,
        string commanderPath = null)
    {
        ArgumentNullException.ThrowIfNull(rule);
        ArgumentException.ThrowIfNullOrWhiteSpace(filePath);

        if (string.IsNullOrWhiteSpace(rule.Arguments))
        {
            return new[] {filePath};
        }

        var fileName = Path.GetFileName(filePath);
        var directory = Path.GetDirectoryName(filePath) ?? string.Empty;
        return rule.Arguments.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(argument => ExpandCommanderPathMacros(argument
                .Replace("{file}", filePath, StringComparison.OrdinalIgnoreCase)
                .Replace("{name}", fileName, StringComparison.OrdinalIgnoreCase)
                .Replace("{directory}", directory, StringComparison.OrdinalIgnoreCase), commanderPath))
            .ToArray();
    }

    public static string ExpandCommanderPathMacros(string value, string commanderPath = null)
    {
        if (string.IsNullOrEmpty(value))
        {
            return value;
        }

        var installPath = (commanderPath ?? AppContext.BaseDirectory).TrimEnd(
            Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        var installDrive = Path.GetPathRoot(installPath) ?? string.Empty;
        return value
            .Replace("%commander_path%", installPath, StringComparison.OrdinalIgnoreCase)
            .Replace("%commander_drive%", installDrive, StringComparison.OrdinalIgnoreCase);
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
                rule.Executable.Contains('|') || rule.Executable.Contains('\n') || rule.Executable.Contains('\r') ||
                rule.Arguments?.Contains('|') == true || rule.Arguments?.Contains('\n') == true ||
                rule.Arguments?.Contains('\r') == true)
            {
                throw new InvalidDataException("Association fields cannot contain '|', CR, or LF.");
            }
        }
    }
}
