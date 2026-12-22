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
        "# TC-compatible %P (directory), %N (name), %E (extension), %B (base name), %L (full path), and %M (all selected paths) are also supported.\n" +
        "# An argument exactly equal to {files}, %2, or %M expands to all selected files.\n" +
        "# %1 starts the program once per selected file; %10 is not treated as %1.\n" +
        "# Executable and arguments support %commander_path% and %commander_drive%.\n" +
        "# With no arguments configured, the focused file is passed as the only argument.\n" +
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
        string commanderPath = null) => BuildArguments(rule, filePath, new[] {filePath}, commanderPath);

    public static IReadOnlyList<string> BuildArguments(
        InternalAssociationRule rule,
        IReadOnlyList<string> filePaths,
        string commanderPath = null)
    {
        ArgumentNullException.ThrowIfNull(filePaths);
        if (filePaths.Count == 0)
        {
            throw new ArgumentException("At least one valid file path is required.", nameof(filePaths));
        }

        return BuildArguments(rule, filePaths[0], filePaths, commanderPath);
    }

    public static IReadOnlyList<string> BuildArguments(
        InternalAssociationRule rule,
        string focusedFile,
        IReadOnlyList<string> selectedFilePaths,
        string commanderPath = null)
    {
        ArgumentNullException.ThrowIfNull(rule);
        ArgumentException.ThrowIfNullOrWhiteSpace(focusedFile);
        ArgumentNullException.ThrowIfNull(selectedFilePaths);
        if (selectedFilePaths.Count == 0 || selectedFilePaths.Any(string.IsNullOrWhiteSpace))
        {
            throw new ArgumentException("At least one valid selected file path is required.", nameof(selectedFilePaths));
        }

        var fileName = Path.GetFileName(focusedFile);
        var directory = Path.GetDirectoryName(focusedFile) ?? string.Empty;
        if (string.IsNullOrWhiteSpace(rule.Arguments))
        {
            return new[] {focusedFile};
        }

        return rule.Arguments.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .SelectMany(argument => string.Equals(argument, "{files}", StringComparison.OrdinalIgnoreCase) ||
                                    string.Equals(argument, "%2", StringComparison.OrdinalIgnoreCase) ||
                                    string.Equals(argument, "%M", StringComparison.OrdinalIgnoreCase)
                ? selectedFilePaths
                : new[]
                {
                    ExpandCommanderPathMacros(ReplaceTotalCommanderParameters(
                        ReplaceFileParameter(argument
                            .Replace("{file}", focusedFile, StringComparison.OrdinalIgnoreCase)
                            .Replace("{name}", fileName, StringComparison.OrdinalIgnoreCase)
                            .Replace("{directory}", directory, StringComparison.OrdinalIgnoreCase), focusedFile),
                        focusedFile, selectedFilePaths), commanderPath)
                })
            .ToArray();
    }

    public static IReadOnlyList<string[]> BuildArgumentSets(
        InternalAssociationRule rule,
        string focusedFile,
        IReadOnlyList<string> selectedFilePaths,
        string commanderPath = null)
    {
        ArgumentNullException.ThrowIfNull(rule);
        ArgumentException.ThrowIfNullOrWhiteSpace(focusedFile);
        ArgumentNullException.ThrowIfNull(selectedFilePaths);
        if (selectedFilePaths.Count == 0 || selectedFilePaths.Any(string.IsNullOrWhiteSpace))
        {
            throw new ArgumentException("At least one valid selected file path is required.", nameof(selectedFilePaths));
        }

        var hasSingleFileParameter = ContainsFileParameter(rule.Arguments, "%1");
        var hasMultiFileParameter = (rule.Arguments ?? string.Empty).Split(';', StringSplitOptions.TrimEntries)
            .Any(argument => string.Equals(argument, "%2", StringComparison.OrdinalIgnoreCase));
        if (hasSingleFileParameter && hasMultiFileParameter)
        {
            throw new InvalidDataException("Association arguments cannot combine %1 and %2.");
        }

        if (!hasSingleFileParameter)
        {
            return new[] {BuildArguments(rule, focusedFile, selectedFilePaths, commanderPath).ToArray()};
        }

        return selectedFilePaths
            .Select(filePath => BuildArguments(rule, filePath, new[] {filePath}, commanderPath).ToArray())
            .ToArray();
    }

    private static bool ContainsFileParameter(string value, string parameter)
    {
        if (string.IsNullOrEmpty(value))
        {
            return false;
        }

        for (var index = 0; index <= value.Length - parameter.Length; index++)
        {
            if (value.AsSpan(index).StartsWith(parameter, StringComparison.OrdinalIgnoreCase) &&
                (index + parameter.Length == value.Length || !char.IsDigit(value[index + parameter.Length])))
            {
                return true;
            }
        }

        return false;
    }

    private static string ReplaceTotalCommanderParameters(string value, string focusedFile,
        IReadOnlyList<string> selectedFilePaths)
    {
        var directory = Path.GetDirectoryName(focusedFile) ?? string.Empty;
        var name = Path.GetFileName(focusedFile);
        var extension = Path.GetExtension(focusedFile).TrimStart('.');
        var baseName = Path.GetFileNameWithoutExtension(focusedFile);
        return value
            .Replace("%P", directory + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase)
            .Replace("%N", name, StringComparison.OrdinalIgnoreCase)
            .Replace("%E", extension, StringComparison.OrdinalIgnoreCase)
            .Replace("%B", baseName, StringComparison.OrdinalIgnoreCase)
            .Replace("%L", focusedFile, StringComparison.OrdinalIgnoreCase);
    }

    private static string ReplaceFileParameter(string value, string filePath)
    {
        var builder = new StringBuilder(value.Length);
        for (var index = 0; index < value.Length;)
        {
            if (index <= value.Length - 2 && value.AsSpan(index).StartsWith("%1", StringComparison.OrdinalIgnoreCase) &&
                (index + 2 == value.Length || !char.IsDigit(value[index + 2])))
            {
                builder.Append(filePath);
                index += 2;
            }
            else
            {
                builder.Append(value[index]);
                index++;
            }
        }

        return builder.ToString();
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
