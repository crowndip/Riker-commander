using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using RikerCommander.Services.Abstractions;
using RikerCommander.Services.Abstractions.Models.MultiRename;

namespace RikerCommander.Services;

/// <summary>
/// Builds and executes Total Commander-style multi-rename plans.
/// Execution uses a two-phase rename through unique sibling names so swaps,
/// case-only renames and cycles are safe. A failed phase is rolled back on a
/// best-effort basis and is always reported to the caller.
/// </summary>
public sealed class MultiRenameService : IMultiRenameService
{
    private static readonly TimeSpan RegexTimeout = TimeSpan.FromSeconds(1);
    private static readonly Regex PlaceholderRegex = new(
        @"\[(?<key>[A-Za-z])(?<args>-?\d+(?:[-,]-?\d*)?)?\]",
        RegexOptions.Compiled | RegexOptions.CultureInvariant,
        RegexTimeout);
    private static readonly HashSet<string> WindowsReservedNames = new(
        new[]
        {
            "CON", "PRN", "AUX", "NUL",
            "COM1", "COM2", "COM3", "COM4", "COM5", "COM6", "COM7", "COM8", "COM9",
            "LPT1", "LPT2", "LPT3", "LPT4", "LPT5", "LPT6", "LPT7", "LPT8", "LPT9"
        },
        StringComparer.OrdinalIgnoreCase);

    private readonly IFileService _fileService;
    private readonly IDirectoryService _directoryService;
    private readonly IPathService _pathService;
    private readonly StringComparer _pathComparer;
    private readonly object _undoLock = new();
    private IReadOnlyList<UndoRename> _lastSuccessfulRenames = Array.Empty<UndoRename>();

    public bool CanUndo
    {
        get
        {
            lock (_undoLock)
            {
                return _lastSuccessfulRenames.Count > 0;
            }
        }
    }

    public MultiRenameService(
        IFileService fileService,
        IDirectoryService directoryService,
        IPathService pathService)
    {
        _fileService = fileService;
        _directoryService = directoryService;
        _pathService = pathService;
        _pathComparer = OperatingSystem.IsWindows()
            ? StringComparer.OrdinalIgnoreCase
            : StringComparer.Ordinal;
    }

    public IReadOnlyList<MultiRenamePreview> BuildPreview(
        IReadOnlyList<MultiRenameItem> items,
        MultiRenameRule rule)
    {
        ArgumentNullException.ThrowIfNull(items);
        ArgumentNullException.ThrowIfNull(rule);

        var orderedItems = OrderItems(items, rule).ToArray();
        var previews = new List<MultiRenamePreview>(orderedItems.Length);
        var selectedPaths = new HashSet<string>(orderedItems.Select(item => item.FullPath), _pathComparer);
        var plannedPaths = new HashSet<string>(_pathComparer);
        var counter = rule.CounterStart;
        Regex replacementRegex = null;
        string ruleError = null;

        if (rule.UseRegex && !string.IsNullOrEmpty(rule.SearchFor))
        {
            try
            {
                replacementRegex = new Regex(
                    rule.SearchFor,
                    RegexOptions.CultureInvariant
                    | (rule.CaseSensitive ? RegexOptions.None : RegexOptions.IgnoreCase),
                    RegexTimeout);
            }
            catch (ArgumentException ex)
            {
                ruleError = $"Invalid regular expression: {ex.Message}";
            }
        }

        foreach (var item in orderedItems)
        {
            var preview = BuildPreview(item, rule, replacementRegex, counter);
            counter += rule.CounterStep;

            if (ruleError is not null)
            {
                preview.IntrinsicError = ruleError;
                preview.Error = ruleError;
            }
            else
            {
                ValidatePreview(preview, selectedPaths, plannedPaths);
            }

            previews.Add(preview);
        }

        return previews;
    }

    public MultiRenameResult Apply(IReadOnlyList<MultiRenamePreview> previews)
    {
        ArgumentNullException.ThrowIfNull(previews);

        Revalidate(previews);

        var validationErrors = previews
            .Where(preview => preview.Included && preview.Error is not null)
            .Select(preview => $"{preview.OldName}: {preview.Error}")
            .ToArray();
        if (validationErrors.Length > 0)
        {
            return new MultiRenameResult(0, validationErrors);
        }

        var changes = previews.Where(preview => preview.Included && preview.Changed).ToArray();
        if (changes.Length == 0)
        {
            return new MultiRenameResult(0, Array.Empty<string>());
        }

        var errors = new List<string>();
        var staged = new List<StagedRename>(changes.Length);

        foreach (var preview in changes)
        {
            var temporaryName = GenerateTemporaryName(preview.Item.FullPath);
            if (!Rename(preview.Item.FullPath, temporaryName, preview.Item.IsDirectory))
            {
                errors.Add($"Unable to stage '{preview.OldName}' for renaming.");
                RollBackStaged(staged, errors);

                return new MultiRenameResult(0, errors);
            }

            var parent = _pathService.GetParentDirectory(preview.Item.FullPath);
            var temporaryPath = _pathService.Combine(parent, temporaryName);
            staged.Add(new StagedRename(preview, temporaryPath));
        }

        var finalized = new List<StagedRename>(staged.Count);
        foreach (var rename in staged)
        {
            if (!Rename(rename.TemporaryPath, rename.Preview.NewName, rename.Preview.Item.IsDirectory))
            {
                errors.Add($"Unable to rename '{rename.Preview.OldName}' to '{rename.Preview.NewName}'.");
                RollBackFinalized(finalized, errors);
                RollBackStaged(staged.Except(finalized).ToArray(), errors);

                return new MultiRenameResult(0, errors);
            }

            finalized.Add(rename);
        }

        lock (_undoLock)
        {
            _lastSuccessfulRenames = finalized.Select(rename => new UndoRename(
                    rename.Preview.Item.FullPath,
                    _pathService.Combine(
                        _pathService.GetParentDirectory(rename.Preview.Item.FullPath),
                        rename.Preview.NewName),
                    rename.Preview.Item.IsDirectory))
                .ToArray();
        }

        return new MultiRenameResult(finalized.Count, errors);
    }

    public MultiRenameResult UndoLast()
    {
        IReadOnlyList<UndoRename> entries;
        lock (_undoLock)
        {
            entries = _lastSuccessfulRenames.ToArray();
        }

        if (entries.Count == 0)
        {
            return new MultiRenameResult(0, new[] {"There is no completed multi-rename operation to undo."});
        }

        var currentPaths = new HashSet<string>(entries.Select(entry => entry.FinalPath), _pathComparer);
        var validationErrors = new List<string>();
        foreach (var entry in entries)
        {
            if (!NodeExists(entry.FinalPath, entry.IsDirectory))
            {
                validationErrors.Add($"The renamed item no longer exists: '{entry.FinalPath}'.");
            }

            if (NodeExists(entry.OriginalPath, entry.IsDirectory) && !currentPaths.Contains(entry.OriginalPath))
            {
                validationErrors.Add($"The original name is now occupied: '{entry.OriginalPath}'.");
            }
        }

        if (validationErrors.Count > 0)
        {
            return new MultiRenameResult(0, validationErrors);
        }

        var staged = new List<UndoStage>(entries.Count);
        foreach (var entry in entries)
        {
            var temporaryName = GenerateTemporaryName(entry.FinalPath);
            if (!Rename(entry.FinalPath, temporaryName, entry.IsDirectory))
            {
                var errors = new List<string> {$"Unable to stage '{entry.FinalPath}' for undo."};
                RollBackUndoStaged(staged, errors);
                return new MultiRenameResult(0, errors);
            }

            staged.Add(new UndoStage(
                entry,
                _pathService.Combine(_pathService.GetParentDirectory(entry.FinalPath), temporaryName)));
        }

        var finalized = new List<UndoStage>(staged.Count);
        foreach (var stage in staged)
        {
            var originalName = _pathService.GetFileName(stage.Entry.OriginalPath);
            if (!Rename(stage.TemporaryPath, originalName, stage.Entry.IsDirectory))
            {
                var errors = new List<string>
                {
                    $"Unable to restore '{stage.Entry.OriginalPath}'."
                };
                RollBackUndoFinalized(finalized, errors);
                RollBackUndoStaged(staged.Except(finalized), errors);
                return new MultiRenameResult(0, errors);
            }

            finalized.Add(stage);
        }

        lock (_undoLock)
        {
            _lastSuccessfulRenames = Array.Empty<UndoRename>();
        }

        return new MultiRenameResult(finalized.Count, Array.Empty<string>());
    }

    public void Revalidate(IReadOnlyList<MultiRenamePreview> previews)
    {
        ArgumentNullException.ThrowIfNull(previews);

        var included = previews.Where(preview => preview.Included).ToArray();
        var selectedPaths = new HashSet<string>(
            included.Where(preview => preview.Item is not null).Select(preview => preview.Item.FullPath),
            _pathComparer);
        var plannedPaths = new HashSet<string>(_pathComparer);

        foreach (var preview in previews)
        {
            if (!preview.Included)
            {
                preview.Error = null;
                continue;
            }

            if (preview.Item is null)
            {
                preview.Error = "The rename item is missing.";
                continue;
            }

            // The filesystem can change while the dialog is open. Repeating the
            // collision checks immediately before staging prevents an unrelated
            // item created after preview from becoming a rename destination.
            preview.Error = preview.IntrinsicError;
            if (preview.Error is null)
            {
                ValidatePreview(preview, selectedPaths, plannedPaths);
            }
        }
    }

    private MultiRenamePreview BuildPreview(
        MultiRenameItem item,
        MultiRenameRule rule,
        Regex replacementRegex,
        int counter)
    {
        var originalName = item.Name ?? _pathService.GetFileName(item.FullPath);
        var baseName = item.IsDirectory
            ? originalName
            : _pathService.GetFileNameWithoutExtension(originalName);
        var extension = item.IsDirectory ? string.Empty : _pathService.GetExtension(originalName);
        var timestamp = item.LastModifiedDateTime == DateTime.MinValue
            ? DateTime.Now
            : item.LastModifiedDateTime;

        string Expand(string pattern)
        {
            var inlineCase = 0;
            return PlaceholderRegex.Replace(pattern ?? string.Empty, match =>
            {
                var key = match.Groups["key"].Value;
                var args = match.Groups["args"].Value;
                if (key is "U" or "L" or "n")
                {
                    inlineCase = key switch {"U" => 1, "L" => -1, _ => 2};
                    return string.Empty;
                }

                var expanded = key switch
                {
                    "N" => Slice(baseName, args),
                    "E" => Slice(extension, args),
                    "P" => Slice(_pathService.GetFileName(_pathService.GetParentDirectory(item.FullPath)), args),
                    "G" => Slice(_pathService.GetFileName(_pathService.GetParentDirectory(
                        _pathService.GetParentDirectory(item.FullPath))), args),
                    "C" => counter.ToString(CultureInfo.InvariantCulture)
                        .PadLeft(Math.Max(1, rule.CounterDigits), '0'),
                    "Y" => timestamp.ToString("yyyy", CultureInfo.InvariantCulture),
                    "M" => timestamp.ToString("MM", CultureInfo.InvariantCulture),
                    "D" => timestamp.ToString("dd", CultureInfo.InvariantCulture),
                    "h" => timestamp.ToString("HH", CultureInfo.InvariantCulture),
                    "m" => timestamp.ToString("mm", CultureInfo.InvariantCulture),
                    "s" => timestamp.ToString("ss", CultureInfo.InvariantCulture),
                    _ => match.Value
                };

                return ApplyInlineCase(expanded, inlineCase);
            });
        }

        var name = Expand(rule.NamePattern);
        var newExtension = item.IsDirectory ? string.Empty : Expand(rule.ExtensionPattern);
        var combined = string.IsNullOrEmpty(newExtension) ? name : $"{name}.{newExtension}";
        combined = ApplyReplacement(combined, rule, replacementRegex);
        combined = ApplyCase(combined, rule.Case);

        return new MultiRenamePreview
        {
            Item = item,
            OldName = originalName,
            NewName = combined
        };
    }

    private void ValidatePreview(
        MultiRenamePreview preview,
        ISet<string> selectedPaths,
        ISet<string> plannedPaths)
    {
        preview.Error = ValidateName(preview.NewName);
        if (preview.Error is not null)
        {
            return;
        }

        var parent = _pathService.GetParentDirectory(preview.Item.FullPath);
        var destination = _pathService.Combine(parent, preview.NewName);
        if (!plannedPaths.Add(destination))
        {
            preview.Error = "Another selected item has the same destination name.";

            return;
        }

        var destinationExists = _fileService.CheckIfExists(destination)
                                || _directoryService.CheckIfExists(destination);
        if (destinationExists && !selectedPaths.Contains(destination))
        {
            preview.Error = "The destination name is already used by an unselected item.";
        }
    }

    private static string ValidateName(string name)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            return "The new name is empty.";
        }

        if (name is "." or "..")
        {
            return "The new name is a reserved path component.";
        }

        if (name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0
            || name.Contains(Path.DirectorySeparatorChar)
            || name.Contains(Path.AltDirectorySeparatorChar))
        {
            return "The new name contains invalid characters.";
        }

        if (OperatingSystem.IsWindows())
        {
            var stem = Path.GetFileNameWithoutExtension(name);
            if (WindowsReservedNames.Contains(stem))
            {
                return "The new name is reserved by Windows.";
            }

            if (name.EndsWith(' ') || name.EndsWith('.'))
            {
                return "Windows names cannot end with a space or period.";
            }
        }

        return null;
    }

    private string GenerateTemporaryName(string sourcePath)
    {
        var parent = _pathService.GetParentDirectory(sourcePath);
        string temporaryName;
        string temporaryPath;

        do
        {
            temporaryName = $".rikercommander-rename-{Guid.NewGuid():N}.tmp";
            temporaryPath = _pathService.Combine(parent, temporaryName);
        }
        while (_fileService.CheckIfExists(temporaryPath)
               || _directoryService.CheckIfExists(temporaryPath));

        return temporaryName;
    }

    private bool Rename(string sourcePath, string newName, bool isDirectory) =>
        isDirectory
            ? _directoryService.Rename(sourcePath, newName)
            : _fileService.Rename(sourcePath, newName);

    private void RollBackStaged(IEnumerable<StagedRename> staged, ICollection<string> errors)
    {
        foreach (var rename in staged.Reverse())
        {
            if (!Rename(rename.TemporaryPath, rename.Preview.OldName, rename.Preview.Item.IsDirectory))
            {
                errors.Add($"Rollback failed for '{rename.Preview.OldName}' at '{rename.TemporaryPath}'.");
            }
        }
    }

    private void RollBackFinalized(IEnumerable<StagedRename> finalized, ICollection<string> errors)
    {
        foreach (var rename in finalized.Reverse())
        {
            var parent = _pathService.GetParentDirectory(rename.Preview.Item.FullPath);
            var finalPath = _pathService.Combine(parent, rename.Preview.NewName);
            if (!Rename(finalPath, rename.Preview.OldName, rename.Preview.Item.IsDirectory))
            {
                errors.Add($"Rollback failed for finalized rename '{rename.Preview.NewName}'.");
            }
        }
    }

    private static string ApplyReplacement(string value, MultiRenameRule rule, Regex replacementRegex)
    {
        if (string.IsNullOrEmpty(rule.SearchFor))
        {
            return value;
        }

        if (replacementRegex is not null)
        {
            try
            {
                return replacementRegex.Replace(value, rule.ReplaceWith ?? string.Empty);
            }
            catch (RegexMatchTimeoutException)
            {
                return value;
            }
        }

        return value.Replace(
            rule.SearchFor,
            rule.ReplaceWith ?? string.Empty,
            rule.CaseSensitive ? StringComparison.Ordinal : StringComparison.OrdinalIgnoreCase);
    }

    private static IEnumerable<MultiRenameItem> OrderItems(
        IReadOnlyList<MultiRenameItem> items,
        MultiRenameRule rule)
    {
        IEnumerable<MultiRenameItem> ordered = rule.SortBy switch
        {
            MultiRenameSort.Name => items.OrderBy(item => item.Name, StringComparer.CurrentCultureIgnoreCase),
            MultiRenameSort.Extension => items.OrderBy(
                    item => item.IsDirectory ? string.Empty : Path.GetExtension(item.Name),
                    StringComparer.CurrentCultureIgnoreCase)
                .ThenBy(item => item.Name, StringComparer.CurrentCultureIgnoreCase),
            MultiRenameSort.ModifiedDate => items.OrderBy(item => item.LastModifiedDateTime)
                .ThenBy(item => item.Name, StringComparer.CurrentCultureIgnoreCase),
            MultiRenameSort.Size => items.OrderBy(item => item.Size)
                .ThenBy(item => item.Name, StringComparer.CurrentCultureIgnoreCase),
            _ => items
        };

        return rule.SortDescending ? ordered.Reverse() : ordered;
    }

    private bool NodeExists(string path, bool isDirectory) => isDirectory
        ? _directoryService.CheckIfExists(path)
        : _fileService.CheckIfExists(path);

    private void RollBackUndoStaged(IEnumerable<UndoStage> staged, ICollection<string> errors)
    {
        foreach (var stage in staged.Reverse())
        {
            if (!Rename(stage.TemporaryPath, _pathService.GetFileName(stage.Entry.FinalPath), stage.Entry.IsDirectory))
            {
                errors.Add($"Undo rollback failed for '{stage.Entry.FinalPath}'.");
            }
        }
    }

    private void RollBackUndoFinalized(IEnumerable<UndoStage> finalized, ICollection<string> errors)
    {
        foreach (var stage in finalized.Reverse())
        {
            if (!Rename(stage.Entry.OriginalPath, _pathService.GetFileName(stage.Entry.FinalPath), stage.Entry.IsDirectory))
            {
                errors.Add($"Undo rollback failed for restored item '{stage.Entry.OriginalPath}'.");
            }
        }
    }

    private static string ApplyInlineCase(string value, int mode)
    {
        if (string.IsNullOrEmpty(value))
        {
            return value;
        }

        var textInfo = CultureInfo.CurrentCulture.TextInfo;
        return mode switch
        {
            1 => textInfo.ToUpper(value),
            -1 => textInfo.ToLower(value),
            2 => textInfo.ToUpper(value[..1]) + textInfo.ToLower(value[1..]),
            _ => value
        };
    }

    private static string ApplyCase(string value, MultiRenameCase mode)
    {
        if (string.IsNullOrEmpty(value))
        {
            return value;
        }

        return mode switch
        {
            MultiRenameCase.Lower => value.ToLower(CultureInfo.CurrentCulture),
            MultiRenameCase.Upper => value.ToUpper(CultureInfo.CurrentCulture),
            MultiRenameCase.TitleCase => CultureInfo.CurrentCulture.TextInfo.ToTitleCase(
                value.ToLower(CultureInfo.CurrentCulture)),
            MultiRenameCase.FirstUpper => char.ToUpper(value[0], CultureInfo.CurrentCulture)
                                          + value[1..].ToLower(CultureInfo.CurrentCulture),
            _ => value
        };
    }

    private static string Slice(string value, string arguments)
    {
        if (string.IsNullOrEmpty(arguments) || string.IsNullOrEmpty(value))
        {
            return value;
        }

        var separatorIndex = arguments.IndexOfAny(new[] {'-', ','}, arguments[0] == '-' ? 1 : 0);
        var startText = separatorIndex < 0 ? arguments : arguments[..separatorIndex];
        if (!int.TryParse(startText, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var start))
        {
            return value;
        }

        var startIndex = start < 0 ? value.Length + start : start - 1;
        startIndex = Math.Clamp(startIndex, 0, value.Length);
        if (separatorIndex < 0)
        {
            return value[startIndex..];
        }

        var endText = arguments[(separatorIndex + 1)..];
        if (endText.Length == 0)
        {
            return value[startIndex..];
        }

        if (!int.TryParse(endText, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var end))
        {
            return value;
        }

        int endExclusive;
        if (arguments[separatorIndex] == ',')
        {
            if (end <= 0)
            {
                return string.Empty;
            }
            endExclusive = startIndex + end;
        }
        else
        {
            endExclusive = end < 0
                ? value.Length + end + 1
                : start < 0 ? value.Length - end + 1 : end;
        }

        endExclusive = Math.Clamp(endExclusive, startIndex, value.Length);
        return value[startIndex..endExclusive];
    }

    private sealed class StagedRename
    {
        public StagedRename(MultiRenamePreview preview, string temporaryPath)
        {
            Preview = preview;
            TemporaryPath = temporaryPath;
        }

        public MultiRenamePreview Preview { get; }

        public string TemporaryPath { get; }
    }

    private sealed record UndoRename(string OriginalPath, string FinalPath, bool IsDirectory);

    private sealed record UndoStage(UndoRename Entry, string TemporaryPath);
}
