using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Xml;

namespace RikerCommander.ViewModels.Implementations.MainWindow;

/// <summary>
/// One ordered external Quick View provider. Providers use a deliberately small,
/// cross-platform contract: Riker Commander starts the configured executable
/// directly, passes the selected file as one argument, and displays bounded
/// UTF-8 standard output. A provider never runs through a command shell.
/// </summary>
public sealed class QuickViewProviderDefinition
{
    public QuickViewProviderDefinition(string name, IReadOnlyList<string> masks, string executable)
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
        return !string.IsNullOrEmpty(fileName) && Masks.Any(mask => WildcardMatches(fileName, mask));
    }

    public static bool WildcardMatches(string value, string pattern)
    {
        if (string.IsNullOrEmpty(value) || string.IsNullOrWhiteSpace(pattern))
        {
            return false;
        }

        var valueIndex = 0;
        var patternIndex = 0;
        var starIndex = -1;
        var retryValueIndex = 0;
        while (valueIndex < value.Length)
        {
            if (patternIndex < pattern.Length &&
                (pattern[patternIndex] == '?' ||
                 char.ToUpperInvariant(pattern[patternIndex]) == char.ToUpperInvariant(value[valueIndex])))
            {
                valueIndex++;
                patternIndex++;
                continue;
            }

            if (patternIndex < pattern.Length && pattern[patternIndex] == '*')
            {
                starIndex = patternIndex++;
                retryValueIndex = valueIndex;
                continue;
            }

            if (starIndex >= 0)
            {
                patternIndex = starIndex + 1;
                valueIndex = ++retryValueIndex;
                continue;
            }

            return false;
        }

        while (patternIndex < pattern.Length && pattern[patternIndex] == '*')
        {
            patternIndex++;
        }

        return patternIndex == pattern.Length;
    }
}

public static class QuickViewProviderRegistry
{
    public const string Header =
        "# Riker Commander plugin registry.\n" +
        "# Quick View provider: viewer|name|masks|absolute executable path\n" +
        "# Thumbnail provider: thumbnail|name|masks|absolute executable path\n" +
        "# Custom column provider: content|column name|masks|absolute executable path\n" +
        "# Masks use * and ?, with semicolon-separated alternatives.\n" +
        "# The selected path is passed as exactly one argument. Viewer/content stdout is UTF-8 text; thumbnail stdout is an image.\n" +
        "# Example: viewer|PDF text|*.pdf|/usr/local/bin/riker-pdf-preview\n" +
        "# Example: thumbnail|PDF cover|*.pdf|/usr/local/bin/riker-pdf-thumbnail\n" +
        "# Example: content|Author|*.pdf;*.docx|/usr/local/bin/riker-document-author\n" +
        "# Other reserved kinds: packer, filesystem. Disabled entries start with #.\n";

    public static IReadOnlyList<QuickViewProviderDefinition> Parse(IEnumerable<string> lines)
    {
        var result = new List<QuickViewProviderDefinition>();
        foreach (var rawLine in lines ?? Array.Empty<string>())
        {
            var line = rawLine?.Trim();
            if (string.IsNullOrWhiteSpace(line) || line.StartsWith('#'))
            {
                continue;
            }

            var parts = line.Split('|', StringSplitOptions.TrimEntries);
            if (parts.Length != 4 || !string.Equals(parts[0], "viewer", StringComparison.OrdinalIgnoreCase) ||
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

            result.Add(new QuickViewProviderDefinition(parts[1], masks, parts[3]));
        }

        return result;
    }

    public static IReadOnlyList<QuickViewProviderDefinition> Load(string path)
    {
        try
        {
            return File.Exists(path) ? Parse(File.ReadLines(path)) : Array.Empty<QuickViewProviderDefinition>();
        }
        catch (IOException)
        {
            return Array.Empty<QuickViewProviderDefinition>();
        }
        catch (UnauthorizedAccessException)
        {
            return Array.Empty<QuickViewProviderDefinition>();
        }
    }

    public static QuickViewProviderDefinition FindProvider(string path, string filePath)
    {
        return Load(path).FirstOrDefault(provider => provider.Matches(filePath));
    }

    public static string GetDefaultPath()
    {
        string root;
        if (RuntimeInformation.IsOSPlatform(OSPlatform.Linux))
        {
            root = Environment.GetEnvironmentVariable("XDG_CONFIG_HOME");
            if (string.IsNullOrWhiteSpace(root))
            {
                var home = Environment.GetEnvironmentVariable("HOME");
                root = string.IsNullOrWhiteSpace(home)
                    ? Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData)
                    : Path.Combine(home, ".config");
            }
        }
        else
        {
            root = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
        }

        var directory = Path.Combine(string.IsNullOrWhiteSpace(root) ? AppContext.BaseDirectory : root,
            "RikerCommander");
        return Path.Combine(directory, "plugins.txt");
    }
}

public sealed class QuickViewProviderResult
{
    public QuickViewProviderResult(string content, string statusMessage)
    {
        Content = content ?? string.Empty;
        StatusMessage = statusMessage ?? string.Empty;
    }

    public string Content { get; }

    public string StatusMessage { get; }
}

public static class QuickViewProviderRunner
{
    public const int MaximumOutputCharacters = 1024 * 1024;
    public const int MaximumErrorCharacters = 64 * 1024;
    public static readonly TimeSpan Timeout = TimeSpan.FromSeconds(15);

    public static ProcessStartInfo CreateStartInfo(QuickViewProviderDefinition provider, string filePath)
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
            StandardOutputEncoding = Encoding.UTF8,
            StandardErrorEncoding = Encoding.UTF8,
            CreateNoWindow = true,
            WorkingDirectory = Path.GetDirectoryName(Path.GetFullPath(filePath)) ?? AppContext.BaseDirectory
        };
        startInfo.ArgumentList.Add(Path.GetFullPath(filePath));
        startInfo.Environment["RIKER_COMMANDER_QUICK_VIEW"] = "1";
        startInfo.Environment["RIKER_COMMANDER_OUTPUT_FORMAT"] = "text/plain; charset=utf-8";
        return startInfo;
    }

    public static async Task<QuickViewProviderResult> TryRunAsync(
        string registryPath,
        string filePath,
        CancellationToken cancellationToken)
    {
        var provider = QuickViewProviderRegistry.FindProvider(registryPath, filePath);
        if (provider is null)
        {
            return null;
        }

        if (!File.Exists(provider.Executable))
        {
            return new QuickViewProviderResult(string.Empty,
                $"Quick View provider '{provider.Name}' was not found: {provider.Executable}");
        }

        using var process = new Process {StartInfo = CreateStartInfo(provider, filePath)};
        try
        {
            if (!process.Start())
            {
                return new QuickViewProviderResult(string.Empty,
                    $"Quick View provider '{provider.Name}' could not be started.");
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
                return new QuickViewProviderResult(string.Empty,
                    $"Quick View provider '{provider.Name}' exceeded the {Timeout.TotalSeconds:0}-second limit and was stopped.");
            }

            var output = await outputTask;
            var error = await errorTask;
            if (process.ExitCode != 0)
            {
                var detail = string.IsNullOrWhiteSpace(error.Text)
                    ? $"exit code {process.ExitCode}"
                    : error.Text.Trim();
                return new QuickViewProviderResult(string.Empty,
                    $"Quick View provider '{provider.Name}' failed: {detail}");
            }

            if (string.IsNullOrEmpty(output.Text))
            {
                return new QuickViewProviderResult(string.Empty,
                    $"Quick View provider '{provider.Name}' returned no preview text.");
            }

            var suffix = output.Truncated ? $"; output limited to {MaximumOutputCharacters:N0} characters" : string.Empty;
            return new QuickViewProviderResult(output.Text,
                $"provider: {provider.Name}{suffix}");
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
            return new QuickViewProviderResult(string.Empty,
                $"Quick View provider '{provider.Name}' could not run: {exception.Message}");
        }
    }

    private static async Task<BoundedText> ReadBoundedAsync(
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

public sealed class OfficeDocumentPreviewResult
{
    public OfficeDocumentPreviewResult(string content, string format)
    {
        Content = content;
        Format = format;
    }

    public string Content { get; }

    public string Format { get; }
}

/// <summary>
/// Bounded, read-only text extraction for modern Office and OpenDocument files.
/// It never expands an archive entry to disk and disables DTD processing.
/// </summary>
public static class OfficeDocumentQuickView
{
    private const long MaximumArchiveBytes = 100L * 1024 * 1024;
    private const long MaximumXmlEntryBytes = 8L * 1024 * 1024;
    private const int MaximumOutputCharacters = 1024 * 1024;

    private static readonly HashSet<string> SupportedExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".docx", ".docm", ".dotx", ".dotm",
        ".xlsx", ".xlsm", ".xltx", ".xltm",
        ".pptx", ".pptm", ".potx", ".potm",
        ".odt", ".ods", ".odp"
    };

    public static bool Supports(string filePath) =>
        SupportedExtensions.Contains(Path.GetExtension(filePath ?? string.Empty));

    public static async Task<OfficeDocumentPreviewResult> ReadAsync(
        string filePath,
        CancellationToken cancellationToken)
    {
        if (!Supports(filePath))
        {
            return null;
        }

        var info = new FileInfo(filePath);
        if (!info.Exists)
        {
            throw new FileNotFoundException("The selected document no longer exists.", filePath);
        }
        if (info.Length > MaximumArchiveBytes)
        {
            throw new InvalidDataException($"Document preview is limited to {MaximumArchiveBytes / (1024 * 1024)} MiB archives.");
        }

        return await Task.Run(() => ReadCore(filePath, cancellationToken), cancellationToken);
    }

    private static OfficeDocumentPreviewResult ReadCore(string filePath, CancellationToken cancellationToken)
    {
        using var archive = ZipFile.OpenRead(filePath);
        var extension = Path.GetExtension(filePath).ToLowerInvariant();
        var entries = SelectEntries(archive, extension).ToArray();
        if (entries.Length == 0)
        {
            throw new InvalidDataException("The document contains no supported preview content.");
        }

        var output = new StringBuilder();
        foreach (var entry in entries)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (entry.Length > MaximumXmlEntryBytes)
            {
                throw new InvalidDataException($"Preview entry '{entry.FullName}' exceeds the 8 MiB safety limit.");
            }

            AppendXmlText(entry, output, cancellationToken);
            if (output.Length >= MaximumOutputCharacters)
            {
                output.Length = MaximumOutputCharacters;
                output.AppendLine().Append("[Preview truncated]");
                break;
            }
        }

        var content = output.ToString().Trim();
        if (string.IsNullOrWhiteSpace(content))
        {
            content = "[The document contains no extractable text.]";
        }

        return new OfficeDocumentPreviewResult(content, FormatName(extension));
    }

    private static IEnumerable<ZipArchiveEntry> SelectEntries(ZipArchive archive, string extension)
    {
        if (extension is ".odt" or ".ods" or ".odp")
        {
            var content = archive.GetEntry("content.xml");
            return content is null ? Array.Empty<ZipArchiveEntry>() : new[] {content};
        }

        if (extension is ".docx" or ".docm" or ".dotx" or ".dotm")
        {
            return archive.Entries
                .Where(entry => entry.FullName == "word/document.xml" ||
                                entry.FullName.StartsWith("word/header", StringComparison.Ordinal) &&
                                entry.FullName.EndsWith(".xml", StringComparison.OrdinalIgnoreCase) ||
                                entry.FullName.StartsWith("word/footer", StringComparison.Ordinal) &&
                                entry.FullName.EndsWith(".xml", StringComparison.OrdinalIgnoreCase) ||
                                entry.FullName is "word/footnotes.xml" or "word/endnotes.xml" or "word/comments.xml")
                .OrderBy(entry => entry.FullName, StringComparer.Ordinal);
        }

        if (extension is ".pptx" or ".pptm" or ".potx" or ".potm")
        {
            return archive.Entries
                .Where(entry => entry.FullName.StartsWith("ppt/slides/slide", StringComparison.Ordinal) &&
                                entry.FullName.EndsWith(".xml", StringComparison.OrdinalIgnoreCase))
                .OrderBy(entry => NaturalNumber(entry.FullName))
                .ThenBy(entry => entry.FullName, StringComparer.Ordinal);
        }

        return archive.Entries
            .Where(entry => entry.FullName == "xl/sharedStrings.xml" ||
                            entry.FullName.StartsWith("xl/worksheets/sheet", StringComparison.Ordinal) &&
                            entry.FullName.EndsWith(".xml", StringComparison.OrdinalIgnoreCase))
            .OrderBy(entry => entry.FullName == "xl/sharedStrings.xml" ? 0 : 1)
            .ThenBy(entry => NaturalNumber(entry.FullName))
            .ThenBy(entry => entry.FullName, StringComparer.Ordinal);
    }

    private static void AppendXmlText(
        ZipArchiveEntry entry,
        StringBuilder output,
        CancellationToken cancellationToken)
    {
        using var stream = entry.Open();
        var settings = new XmlReaderSettings
        {
            DtdProcessing = DtdProcessing.Prohibit,
            XmlResolver = null,
            IgnoreComments = true,
            IgnoreProcessingInstructions = true,
            MaxCharactersInDocument = MaximumXmlEntryBytes
        };
        using var reader = XmlReader.Create(stream, settings);
        var firstTextInEntry = true;
        while (reader.Read())
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (reader.NodeType != XmlNodeType.Element)
            {
                continue;
            }

            var localName = reader.LocalName;
            if (localName is "br" or "tab" or "p" or "row")
            {
                AppendSeparator(output, localName == "tab" ? "\t" : Environment.NewLine);
                continue;
            }
            if (localName is not ("t" or "v"))
            {
                continue;
            }

            var value = reader.ReadElementContentAsString();
            if (string.IsNullOrWhiteSpace(value))
            {
                continue;
            }
            if (!firstTextInEntry)
            {
                AppendSeparator(output, " ");
            }
            output.Append(value.Trim());
            firstTextInEntry = false;
            if (output.Length >= MaximumOutputCharacters)
            {
                return;
            }
        }

        AppendSeparator(output, Environment.NewLine);
    }

    private static void AppendSeparator(StringBuilder output, string separator)
    {
        if (output.Length == 0 || output.Length >= MaximumOutputCharacters)
        {
            return;
        }
        if (separator == Environment.NewLine && output[^1] == '\n')
        {
            return;
        }
        if (separator == " " && char.IsWhiteSpace(output[^1]))
        {
            return;
        }
        output.Append(separator);
    }

    private static int NaturalNumber(string value)
    {
        var number = 0;
        var multiplier = 1;
        for (var index = value.Length - 1; index >= 0; index--)
        {
            if (!char.IsDigit(value[index]))
            {
                if (multiplier > 1)
                {
                    break;
                }
                continue;
            }
            number += (value[index] - '0') * multiplier;
            multiplier *= 10;
        }
        return number;
    }

    private static string FormatName(string extension) => extension switch
    {
        ".docx" or ".docm" or ".dotx" or ".dotm" => "Word Open XML",
        ".xlsx" or ".xlsm" or ".xltx" or ".xltm" => "Excel Open XML",
        ".pptx" or ".pptm" or ".potx" or ".potm" => "PowerPoint Open XML",
        ".odt" => "OpenDocument Text",
        ".ods" => "OpenDocument Spreadsheet",
        ".odp" => "OpenDocument Presentation",
        _ => "document"
    };
}
