using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using RikerCommander.Services.Abstractions;
using RikerCommander.Services.Abstractions.Models.MultiRename;

namespace RikerCommander.Services;

/// <summary>
/// Persists named multi-rename rules in the user's RikerCommander configuration directory.
/// Writes are staged and atomically committed so an interrupted save does not damage
/// the last usable preset collection.
/// </summary>
public sealed class MultiRenamePresetService : IMultiRenamePresetService
{
    private const int MaximumPresets = 100;
    private const int MaximumPresetNameLength = 80;
    private readonly string _filePath;
    private readonly object _sync = new();
    private readonly JsonSerializerOptions _jsonOptions = new() {WriteIndented = true};

    public MultiRenamePresetService(string filePath = null)
    {
        _filePath = string.IsNullOrWhiteSpace(filePath) ? GetDefaultFilePath() : Path.GetFullPath(filePath);
    }

    public IReadOnlyList<MultiRenamePreset> GetPresets()
    {
        lock (_sync)
        {
            return Load().OrderBy(preset => preset.Name, StringComparer.CurrentCultureIgnoreCase)
                .Select(ClonePreset)
                .ToArray();
        }
    }

    public bool TryGetPreset(string name, out MultiRenameRule rule)
    {
        lock (_sync)
        {
            var normalized = NormalizeName(name);
            var preset = Load().FirstOrDefault(candidate =>
                string.Equals(candidate.Name, normalized, StringComparison.OrdinalIgnoreCase));
            rule = preset is null ? null : CloneRule(preset.Rule);
            return preset is not null;
        }
    }

    public void SavePreset(string name, MultiRenameRule rule)
    {
        ArgumentNullException.ThrowIfNull(rule);
        var normalized = NormalizeName(name);

        lock (_sync)
        {
            var presets = Load();
            var existing = presets.FindIndex(candidate =>
                string.Equals(candidate.Name, normalized, StringComparison.OrdinalIgnoreCase));
            var preset = new MultiRenamePreset {Name = normalized, Rule = CloneRule(rule)};
            if (existing >= 0)
            {
                presets[existing] = preset;
            }
            else
            {
                if (presets.Count >= MaximumPresets)
                {
                    throw new InvalidOperationException($"No more than {MaximumPresets} multi-rename presets can be stored.");
                }

                presets.Add(preset);
            }

            Save(presets);
        }
    }

    public bool DeletePreset(string name)
    {
        lock (_sync)
        {
            var normalized = NormalizeName(name);
            var presets = Load();
            var removed = presets.RemoveAll(candidate =>
                string.Equals(candidate.Name, normalized, StringComparison.OrdinalIgnoreCase)) > 0;
            if (removed)
            {
                Save(presets);
            }

            return removed;
        }
    }

    private List<MultiRenamePreset> Load()
    {
        if (!File.Exists(_filePath))
        {
            return new List<MultiRenamePreset>();
        }

        try
        {
            using var stream = new FileStream(_filePath, FileMode.Open, FileAccess.Read, FileShare.Read);
            var presets = JsonSerializer.Deserialize<List<MultiRenamePreset>>(stream, _jsonOptions)
                          ?? new List<MultiRenamePreset>();
            return presets
                .Where(preset => preset?.Rule is not null && IsValidStoredName(preset.Name))
                .Take(MaximumPresets)
                .ToList();
        }
        catch (JsonException)
        {
            return new List<MultiRenamePreset>();
        }
        catch (IOException)
        {
            return new List<MultiRenamePreset>();
        }
    }

    private void Save(IReadOnlyCollection<MultiRenamePreset> presets)
    {
        var directory = Path.GetDirectoryName(_filePath);
        if (string.IsNullOrWhiteSpace(directory))
        {
            throw new InvalidOperationException("The multi-rename preset path has no parent directory.");
        }

        Directory.CreateDirectory(directory);
        var temporaryPath = _filePath + ".tmp-" + Guid.NewGuid().ToString("N");
        try
        {
            using (var stream = new FileStream(temporaryPath, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                JsonSerializer.Serialize(stream, presets, _jsonOptions);
                stream.Flush(true);
            }

            File.Move(temporaryPath, _filePath, true);
        }
        finally
        {
            if (File.Exists(temporaryPath))
            {
                File.Delete(temporaryPath);
            }
        }
    }

    private static string NormalizeName(string name)
    {
        var normalized = name?.Trim();
        if (!IsValidStoredName(normalized))
        {
            throw new ArgumentException(
                $"A preset name must contain 1 to {MaximumPresetNameLength} printable characters and cannot contain path separators.",
                nameof(name));
        }

        return normalized;
    }

    private static bool IsValidStoredName(string name) =>
        !string.IsNullOrWhiteSpace(name)
        && name.Length <= MaximumPresetNameLength
        && name.IndexOfAny(new[] {Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar}) < 0
        && name.All(character => !char.IsControl(character));

    private static MultiRenamePreset ClonePreset(MultiRenamePreset preset) => new()
    {
        Name = preset.Name,
        Rule = CloneRule(preset.Rule)
    };

    private static MultiRenameRule CloneRule(MultiRenameRule rule) => new()
    {
        NamePattern = rule.NamePattern,
        ExtensionPattern = rule.ExtensionPattern,
        SearchFor = rule.SearchFor,
        ReplaceWith = rule.ReplaceWith,
        UseRegex = rule.UseRegex,
        CaseSensitive = rule.CaseSensitive,
        Case = rule.Case,
        CounterStart = rule.CounterStart,
        CounterStep = rule.CounterStep,
        CounterDigits = rule.CounterDigits,
        SortBy = rule.SortBy,
        SortDescending = rule.SortDescending
    };

    private static string GetDefaultFilePath()
    {
        var root = System.Environment.GetFolderPath(System.Environment.SpecialFolder.ApplicationData);
        if (string.IsNullOrWhiteSpace(root))
        {
            root = System.Environment.GetFolderPath(System.Environment.SpecialFolder.UserProfile);
        }

        return Path.Combine(root, "RikerCommander", "multi-rename-presets.json");
    }
}
