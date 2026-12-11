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
/// An ordered, portable thumbnail provider. The executable receives the selected
/// file as one argument and writes one PNG, JPEG, BMP, GIF, or WebP image to stdout.
/// It is started directly and never through a command shell.
/// </summary>
public sealed class ThumbnailProviderDefinition
{
    public ThumbnailProviderDefinition(string name, IReadOnlyList<string> masks, string executable)
    {
        Name = name;
        Masks = masks;
        Executable = executable;
    }

    public string Name { get; }

    public IReadOnlyList<string> Masks { get; }

    public string Executable { get; }

    public bool Matches(string filePath)
    {
        var fileName = Path.GetFileName(filePath ?? string.Empty);
        return !string.IsNullOrEmpty(fileName) &&
               Masks.Any(mask => QuickViewProviderDefinition.WildcardMatches(fileName, mask));
    }
}

public static class ThumbnailProviderRegistry
{
    public static IReadOnlyList<ThumbnailProviderDefinition> Parse(IEnumerable<string> lines)
    {
        var result = new List<ThumbnailProviderDefinition>();
        foreach (var rawLine in lines ?? Array.Empty<string>())
        {
            var line = rawLine?.Trim();
            if (string.IsNullOrWhiteSpace(line) || line.StartsWith('#'))
            {
                continue;
            }

            var parts = line.Split('|', StringSplitOptions.TrimEntries);
            if (parts.Length != 4 ||
                !string.Equals(parts[0], "thumbnail", StringComparison.OrdinalIgnoreCase) ||
                string.IsNullOrWhiteSpace(parts[1]) || string.IsNullOrWhiteSpace(parts[2]) ||
                string.IsNullOrWhiteSpace(parts[3]) || !Path.IsPathRooted(parts[3]))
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

            result.Add(new ThumbnailProviderDefinition(parts[1], masks, parts[3]));
        }

        return result;
    }

    public static IReadOnlyList<ThumbnailProviderDefinition> Load(string path)
    {
        try
        {
            return File.Exists(path) ? Parse(File.ReadLines(path)) : Array.Empty<ThumbnailProviderDefinition>();
        }
        catch (IOException)
        {
            return Array.Empty<ThumbnailProviderDefinition>();
        }
        catch (UnauthorizedAccessException)
        {
            return Array.Empty<ThumbnailProviderDefinition>();
        }
    }

    public static ThumbnailProviderDefinition FindProvider(string path, string filePath) =>
        Load(path).FirstOrDefault(provider => provider.Matches(filePath));
}

public sealed class ThumbnailProviderResult
{
    public ThumbnailProviderResult(byte[] imageBytes, string statusMessage)
    {
        ImageBytes = imageBytes ?? Array.Empty<byte>();
        StatusMessage = statusMessage ?? string.Empty;
    }

    public byte[] ImageBytes { get; }

    public string StatusMessage { get; }
}

public static class ThumbnailProviderRunner
{
    public const int MaximumOutputBytes = 8 * 1024 * 1024;
    public const int MaximumErrorCharacters = 64 * 1024;
    public static readonly TimeSpan Timeout = TimeSpan.FromSeconds(15);

    public static ProcessStartInfo CreateStartInfo(ThumbnailProviderDefinition provider, string filePath)
    {
        if (provider is null)
        {
            throw new ArgumentNullException(nameof(provider));
        }
        if (string.IsNullOrWhiteSpace(filePath))
        {
            throw new ArgumentException("A file path is required.", nameof(filePath));
        }

        var startInfo = new ProcessStartInfo(provider.Executable)
        {
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            StandardErrorEncoding = Encoding.UTF8,
            CreateNoWindow = true,
            WorkingDirectory = Path.GetDirectoryName(Path.GetFullPath(filePath)) ?? AppContext.BaseDirectory
        };
        startInfo.ArgumentList.Add(Path.GetFullPath(filePath));
        startInfo.Environment["RIKER_COMMANDER_THUMBNAIL"] = "1";
        startInfo.Environment["RIKER_COMMANDER_THUMBNAIL_WIDTH"] = "256";
        startInfo.Environment["RIKER_COMMANDER_THUMBNAIL_HEIGHT"] = "256";
        startInfo.Environment["RIKER_COMMANDER_OUTPUT_FORMAT"] = "image/*";
        return startInfo;
    }

    public static async Task<ThumbnailProviderResult> TryRunAsync(
        string registryPath,
        string filePath,
        CancellationToken cancellationToken)
    {
        var provider = ThumbnailProviderRegistry.FindProvider(registryPath, filePath);
        if (provider is null)
        {
            return null;
        }

        if (!File.Exists(provider.Executable))
        {
            return new ThumbnailProviderResult(Array.Empty<byte>(),
                $"Thumbnail provider '{provider.Name}' was not found: {provider.Executable}");
        }

        using var process = new Process {StartInfo = CreateStartInfo(provider, filePath)};
        try
        {
            if (!process.Start())
            {
                return new ThumbnailProviderResult(Array.Empty<byte>(),
                    $"Thumbnail provider '{provider.Name}' could not be started.");
            }

            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeout.CancelAfter(Timeout);
            var outputTask = ReadBoundedBytesAsync(process.StandardOutput.BaseStream, MaximumOutputBytes, timeout.Token);
            var errorTask = ReadBoundedTextAsync(process.StandardError, MaximumErrorCharacters, timeout.Token);
            try
            {
                await process.WaitForExitAsync(timeout.Token);
            }
            catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
            {
                TryKill(process);
                return new ThumbnailProviderResult(Array.Empty<byte>(),
                    $"Thumbnail provider '{provider.Name}' exceeded the {Timeout.TotalSeconds:0}-second limit and was stopped.");
            }

            var output = await outputTask;
            var error = await errorTask;
            if (process.ExitCode != 0)
            {
                var detail = string.IsNullOrWhiteSpace(error.Text)
                    ? $"exit code {process.ExitCode}"
                    : error.Text.Trim();
                return new ThumbnailProviderResult(Array.Empty<byte>(),
                    $"Thumbnail provider '{provider.Name}' failed: {detail}");
            }

            if (output.Truncated)
            {
                return new ThumbnailProviderResult(Array.Empty<byte>(),
                    $"Thumbnail provider '{provider.Name}' exceeded the {MaximumOutputBytes / (1024 * 1024)} MiB image limit.");
            }
            if (output.Bytes.Length == 0)
            {
                return new ThumbnailProviderResult(Array.Empty<byte>(),
                    $"Thumbnail provider '{provider.Name}' returned no image.");
            }

            return new ThumbnailProviderResult(output.Bytes, $"provider: {provider.Name}");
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
            return new ThumbnailProviderResult(Array.Empty<byte>(),
                $"Thumbnail provider '{provider.Name}' could not run: {exception.Message}");
        }
    }

    private static async Task<BoundedBytes> ReadBoundedBytesAsync(
        Stream stream,
        int maximumBytes,
        CancellationToken cancellationToken)
    {
        using var result = new MemoryStream(Math.Min(maximumBytes, 64 * 1024));
        var buffer = new byte[16 * 1024];
        var truncated = false;
        while (true)
        {
            var read = await stream.ReadAsync(buffer.AsMemory(), cancellationToken);
            if (read == 0)
            {
                break;
            }

            var remaining = maximumBytes - (int)result.Length;
            if (remaining > 0)
            {
                await result.WriteAsync(buffer.AsMemory(0, Math.Min(remaining, read)), cancellationToken);
            }
            if (read > remaining)
            {
                truncated = true;
            }
        }

        return new BoundedBytes(result.ToArray(), truncated);
    }

    private static async Task<BoundedText> ReadBoundedTextAsync(
        StreamReader reader,
        int maximumCharacters,
        CancellationToken cancellationToken)
    {
        var result = new StringBuilder(Math.Min(maximumCharacters, 16 * 1024));
        var buffer = new char[4096];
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

    private readonly struct BoundedBytes
    {
        public BoundedBytes(byte[] bytes, bool truncated)
        {
            Bytes = bytes;
            Truncated = truncated;
        }

        public byte[] Bytes { get; }

        public bool Truncated { get; }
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
/// Bounded LRU cache for provider-produced encoded images. It stores immutable
/// bytes rather than UI bitmaps so every consumer owns and disposes its bitmap.
/// Cache keys include file size and write time, which invalidates stale previews.
/// </summary>
public sealed class ThumbnailMemoryCache
{
    private readonly object _sync = new();
    private readonly int _maximumEntries;
    private readonly long _maximumBytes;
    private readonly Dictionary<string, LinkedListNode<CacheEntry>> _entries = new(StringComparer.Ordinal);
    private readonly LinkedList<CacheEntry> _lru = new();
    private long _totalBytes;

    public ThumbnailMemoryCache(int maximumEntries = 128, long maximumBytes = 64L * 1024 * 1024)
    {
        if (maximumEntries <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(maximumEntries));
        }
        if (maximumBytes <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(maximumBytes));
        }

        _maximumEntries = maximumEntries;
        _maximumBytes = maximumBytes;
    }

    public static ThumbnailMemoryCache Shared { get; } = new();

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

    public long TotalBytes
    {
        get
        {
            lock (_sync)
            {
                return _totalBytes;
            }
        }
    }

    public bool TryGet(string filePath, out byte[] bytes)
    {
        var key = CreateKey(filePath);
        lock (_sync)
        {
            if (!_entries.TryGetValue(key, out var node))
            {
                bytes = null;
                return false;
            }

            _lru.Remove(node);
            _lru.AddFirst(node);
            bytes = node.Value.Bytes.ToArray();
            return true;
        }
    }

    public void Add(string filePath, byte[] bytes)
    {
        if (bytes is null || bytes.Length == 0 || bytes.LongLength > _maximumBytes)
        {
            return;
        }

        var key = CreateKey(filePath);
        lock (_sync)
        {
            if (_entries.TryGetValue(key, out var existing))
            {
                _totalBytes -= existing.Value.Bytes.LongLength;
                _lru.Remove(existing);
                _entries.Remove(key);
            }

            var immutableBytes = bytes.ToArray();
            var node = _lru.AddFirst(new CacheEntry(key, immutableBytes));
            _entries.Add(key, node);
            _totalBytes += immutableBytes.LongLength;

            while (_entries.Count > _maximumEntries || _totalBytes > _maximumBytes)
            {
                var last = _lru.Last;
                if (last is null)
                {
                    break;
                }
                _lru.RemoveLast();
                _entries.Remove(last.Value.Key);
                _totalBytes -= last.Value.Bytes.LongLength;
            }
        }
    }

    private static string CreateKey(string filePath)
    {
        var fullPath = Path.GetFullPath(filePath);
        var info = new FileInfo(fullPath);
        return $"{fullPath}\n{info.Length}\n{info.LastWriteTimeUtc.Ticks}";
    }

    private sealed class CacheEntry
    {
        public CacheEntry(string key, byte[] bytes)
        {
            Key = key;
            Bytes = bytes;
        }

        public string Key { get; }

        public byte[] Bytes { get; }
    }
}
