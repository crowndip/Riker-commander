using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace RikerCommander.ViewModels.Implementations.MainWindow;

/// <summary>
/// A portable content-column provider. Each registry entry contributes one named
/// custom column. The executable receives the selected file as exactly one argument
/// and returns a short UTF-8 value on standard output. It is never run through a shell.
/// </summary>
public sealed class CustomColumnProviderDefinition
{
    public CustomColumnProviderDefinition(string name, IReadOnlyList<string> masks, string executable)
    {
        Name = name;
        Masks = masks;
        Executable = executable;
    }

    public string Name { get; }

    public string ColumnToken => $"content:{Name}";

    public IReadOnlyList<string> Masks { get; }

    public string Executable { get; }

    public bool Matches(string filePath)
    {
        var fileName = Path.GetFileName(filePath ?? string.Empty);
        return !string.IsNullOrEmpty(fileName) &&
               Masks.Any(mask => QuickViewProviderDefinition.WildcardMatches(fileName, mask));
    }
}

public static class CustomColumnProviderRegistry
{
    public const int MaximumVisibleColumns = 4;

    public static IReadOnlyList<CustomColumnProviderDefinition> Parse(IEnumerable<string> lines)
    {
        var result = new List<CustomColumnProviderDefinition>();
        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var rawLine in lines ?? Array.Empty<string>())
        {
            var line = rawLine?.Trim();
            if (string.IsNullOrWhiteSpace(line) || line.StartsWith('#'))
            {
                continue;
            }

            var parts = line.Split('|', StringSplitOptions.TrimEntries);
            if (parts.Length != 4 ||
                !string.Equals(parts[0], "content", StringComparison.OrdinalIgnoreCase) ||
                string.IsNullOrWhiteSpace(parts[1]) || parts[1].Contains(',') ||
                string.IsNullOrWhiteSpace(parts[2]) || string.IsNullOrWhiteSpace(parts[3]) ||
                !Path.IsPathRooted(parts[3]) || !names.Add(parts[1]))
            {
                continue;
            }

            var masks = parts[2]
                .Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Where(mask => !mask.Contains(Path.DirectorySeparatorChar) &&
                               !mask.Contains(Path.AltDirectorySeparatorChar))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToArray();
            if (masks.Length == 0)
            {
                continue;
            }

            result.Add(new CustomColumnProviderDefinition(parts[1], masks, parts[3]));
        }

        return result;
    }

    public static IReadOnlyList<CustomColumnProviderDefinition> Load(string path)
    {
        try
        {
            return File.Exists(path) ? Parse(File.ReadLines(path)) : Array.Empty<CustomColumnProviderDefinition>();
        }
        catch (IOException)
        {
            return Array.Empty<CustomColumnProviderDefinition>();
        }
        catch (UnauthorizedAccessException)
        {
            return Array.Empty<CustomColumnProviderDefinition>();
        }
    }

    public static IReadOnlyList<CustomColumnProviderDefinition> Resolve(
        IEnumerable<string> columnTokens,
        IEnumerable<CustomColumnProviderDefinition> providers)
    {
        var byName = (providers ?? Array.Empty<CustomColumnProviderDefinition>())
            .ToDictionary(provider => provider.Name, StringComparer.OrdinalIgnoreCase);
        var result = new List<CustomColumnProviderDefinition>();
        foreach (var token in columnTokens ?? Array.Empty<string>())
        {
            if (string.IsNullOrWhiteSpace(token) ||
                !token.StartsWith("content:", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            var name = token["content:".Length..].Trim();
            if (byName.TryGetValue(name, out var provider) &&
                result.All(item => !string.Equals(item.Name, provider.Name, StringComparison.OrdinalIgnoreCase)))
            {
                result.Add(provider);
                if (result.Count == MaximumVisibleColumns)
                {
                    break;
                }
            }
        }

        return result;
    }
}

public static class CustomColumnProviderRunner
{
    public const int MaximumOutputCharacters = 4096;
    public const int MaximumErrorCharacters = 8192;
    public static readonly TimeSpan Timeout = TimeSpan.FromSeconds(5);

    public static ProcessStartInfo CreateStartInfo(CustomColumnProviderDefinition provider, string filePath)
    {
        if (provider is null)
        {
            throw new ArgumentNullException(nameof(provider));
        }
        if (string.IsNullOrWhiteSpace(filePath))
        {
            throw new ArgumentException("A file path is required.", nameof(filePath));
        }

        var fullPath = Path.GetFullPath(filePath);
        var startInfo = new ProcessStartInfo(provider.Executable)
        {
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            StandardOutputEncoding = Encoding.UTF8,
            StandardErrorEncoding = Encoding.UTF8,
            CreateNoWindow = true,
            WorkingDirectory = Path.GetDirectoryName(fullPath) ?? AppContext.BaseDirectory
        };
        startInfo.ArgumentList.Add(fullPath);
        startInfo.Environment["RIKER_COMMANDER_CONTENT_COLUMN"] = provider.Name;
        startInfo.Environment["RIKER_COMMANDER_OUTPUT_FORMAT"] = "text/plain; charset=utf-8";
        return startInfo;
    }

    public static async Task<string> TryRunAsync(
        CustomColumnProviderDefinition provider,
        string filePath,
        CancellationToken cancellationToken)
    {
        if (provider is null || !provider.Matches(filePath) || !File.Exists(filePath) ||
            !File.Exists(provider.Executable))
        {
            return string.Empty;
        }

        if (CustomColumnValueCache.Shared.TryGet(provider, filePath, out var cached))
        {
            return cached;
        }

        using var process = new Process {StartInfo = CreateStartInfo(provider, filePath)};
        try
        {
            if (!process.Start())
            {
                return string.Empty;
            }

            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeout.CancelAfter(Timeout);
            var outputTask = ReadBoundedAsync(process.StandardOutput, MaximumOutputCharacters, timeout.Token);
            var errorTask = ReadBoundedAsync(process.StandardError, MaximumErrorCharacters, timeout.Token);
            try
            {
                await process.WaitForExitAsync(timeout.Token);
            }
            catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
            {
                TryKill(process);
                return string.Empty;
            }

            var output = await outputTask;
            await errorTask;
            if (process.ExitCode != 0 || output.Truncated)
            {
                return string.Empty;
            }

            var value = NormalizeValue(output.Text);
            if (!string.IsNullOrEmpty(value))
            {
                CustomColumnValueCache.Shared.Add(provider, filePath, value);
            }
            return value;
        }
        catch (OperationCanceledException)
        {
            TryKill(process);
            throw;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or
                                                   InvalidOperationException or Win32Exception)
        {
            TryKill(process);
            return string.Empty;
        }
    }

    private static string NormalizeValue(string value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return string.Empty;
        }

        var normalized = value.Replace("\r\n", "\n", StringComparison.Ordinal)
            .Replace('\r', '\n');
        var lineBreak = normalized.IndexOf('\n');
        var firstLine = (lineBreak >= 0 ? normalized[..lineBreak] : normalized).Trim();
        return firstLine.Length <= MaximumOutputCharacters
            ? firstLine
            : firstLine[..MaximumOutputCharacters];
    }

    private static async Task<BoundedText> ReadBoundedAsync(
        StreamReader reader,
        int maximumCharacters,
        CancellationToken cancellationToken)
    {
        var result = new StringBuilder(Math.Min(maximumCharacters, 1024));
        var buffer = new char[1024];
        var truncated = false;
        while (true)
        {
            var read = await reader.ReadAsync(buffer.AsMemory(), cancellationToken);
            if (read == 0)
            {
                break;
            }

            var remaining = maximumCharacters - result.Length;
            if (remaining > 0)
            {
                result.Append(buffer, 0, Math.Min(remaining, read));
            }
            if (read > remaining)
            {
                truncated = true;
            }
        }

        return new BoundedText(result.ToString(), truncated);
    }

    private static void TryKill(Process process)
    {
        try
        {
            if (process is {HasExited: false})
            {
                process.Kill(true);
            }
        }
        catch
        {
            // Best-effort cleanup after cancellation or provider failure.
        }
    }

    private readonly struct BoundedText
    {
        public BoundedText(string text, bool truncated)
        {
            Text = text;
            Truncated = truncated;
        }

        public string Text { get; }

        public bool Truncated { get; }
    }
}

/// <summary>
/// Bounded metadata-aware LRU cache for provider values. File size and modification
/// time are part of the key so edited files cannot retain stale custom-column data.
/// </summary>
public sealed class CustomColumnValueCache
{
    private readonly object _sync = new();
    private readonly int _maximumEntries;
    private readonly Dictionary<string, LinkedListNode<CacheEntry>> _entries = new(StringComparer.Ordinal);
    private readonly LinkedList<CacheEntry> _lru = new();

    public CustomColumnValueCache(int maximumEntries = 512)
    {
        if (maximumEntries <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(maximumEntries));
        }
        _maximumEntries = maximumEntries;
    }

    public static CustomColumnValueCache Shared { get; } = new();

    public int Count
    {
        get
        {
            lock (_sync)
            {
                return _entries.Count;
            }
        }
    }

    public bool TryGet(CustomColumnProviderDefinition provider, string filePath, out string value)
    {
        var key = CreateKey(provider, filePath);
        lock (_sync)
        {
            if (!_entries.TryGetValue(key, out var node))
            {
                value = string.Empty;
                return false;
            }

            _lru.Remove(node);
            _lru.AddFirst(node);
            value = node.Value.Value;
            return true;
        }
    }

    public void Add(CustomColumnProviderDefinition provider, string filePath, string value)
    {
        if (provider is null || string.IsNullOrWhiteSpace(value))
        {
            return;
        }

        var key = CreateKey(provider, filePath);
        lock (_sync)
        {
            if (_entries.TryGetValue(key, out var existing))
            {
                _lru.Remove(existing);
                _entries.Remove(key);
            }

            var node = _lru.AddFirst(new CacheEntry(key, value));
            _entries.Add(key, node);
            while (_entries.Count > _maximumEntries && _lru.Last is { } last)
            {
                _lru.RemoveLast();
                _entries.Remove(last.Value.Key);
            }
        }
    }

    private static string CreateKey(CustomColumnProviderDefinition provider, string filePath)
    {
        if (provider is null)
        {
            throw new ArgumentNullException(nameof(provider));
        }

        var fullPath = Path.GetFullPath(filePath);
        var info = new FileInfo(fullPath);
        info.Refresh();
        var length = info.Exists ? info.Length : -1;
        var writeTicks = info.Exists ? info.LastWriteTimeUtc.Ticks : 0;
        return $"{provider.Name}\n{provider.Executable}\n{fullPath}\n{length}\n{writeTicks}";
    }

    private sealed class CacheEntry
    {
        public CacheEntry(string key, string value)
        {
            Key = key;
            Value = value;
        }

        public string Key { get; }

        public string Value { get; }
    }
}
