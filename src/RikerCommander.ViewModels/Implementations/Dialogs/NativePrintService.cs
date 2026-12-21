using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using RikerCommander.Services.Abstractions;

namespace RikerCommander.ViewModels.Implementations.Dialogs;

public sealed class NativePrinter
{
    public string Name { get; }
    public bool IsDefault { get; }
    public string DisplayName => IsDefault ? $"{Name} (default)" : Name;

    public NativePrinter(string name, bool isDefault = false)
    {
        Name = name;
        IsDefault = isDefault;
    }
}

public sealed class NativePrintResult
{
    public bool Succeeded { get; }
    public string Message { get; }

    private NativePrintResult(bool succeeded, string message)
    {
        Succeeded = succeeded;
        Message = message;
    }

    public static NativePrintResult Success(string message) => new(true, message);
    public static NativePrintResult Failure(string message) => new(false, message);
}

/// <summary>
/// Discovers native print queues and submits files without interpolating user-controlled
/// values into a shell command. CUPS receives copies, media and orientation options;
/// Windows uses the registered application's Print/PrintTo shell verb and therefore
/// retains the selected printer driver's configured layout.
/// </summary>
public static class NativePrintService
{
    public static readonly IReadOnlyList<string> PageSizes = new[] {"A4", "Letter", "Legal", "A3"};

    public static async Task<IReadOnlyList<NativePrinter>> DiscoverPrintersAsync(
        CancellationToken cancellationToken = default)
    {
        if (OperatingSystem.IsWindows())
        {
            var result = await RunAsync("powershell.exe", new[]
            {
                "-NoProfile", "-NonInteractive", "-Command",
                "Get-CimInstance Win32_Printer | Sort-Object Name | ForEach-Object { if ($_.Default) { '1' + [char]9 + $_.Name } else { '0' + [char]9 + $_.Name } }"
            }, cancellationToken);
            return result.Started && result.ExitCode == 0
                ? ParseWindowsPrinters(result.StandardOutput)
                : Array.Empty<NativePrinter>();
        }

        var queuesTask = RunAsync("lpstat", new[] {"-a"}, cancellationToken);
        var defaultTask = RunAsync("lpstat", new[] {"-d"}, cancellationToken);
        await Task.WhenAll(queuesTask, defaultTask);
        var queues = await queuesTask;
        var defaultQueue = await defaultTask;
        if (!queues.Started || queues.ExitCode != 0)
        {
            return Array.Empty<NativePrinter>();
        }

        return ParseUnixPrinters(queues.StandardOutput, defaultQueue.StandardOutput);
    }

    public static async Task<NativePrintResult> PrintAsync(
        string sourcePath,
        NativePrinter printer,
        int copies,
        string pageSize,
        bool landscape,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(sourcePath) || !File.Exists(sourcePath))
        {
            return NativePrintResult.Failure("The print source no longer exists.");
        }
        if (copies is < 1 or > 99)
        {
            return NativePrintResult.Failure("Copies must be between 1 and 99.");
        }
        if (!PageSizes.Contains(pageSize, StringComparer.OrdinalIgnoreCase))
        {
            return NativePrintResult.Failure("Select a supported paper size.");
        }

        ProcessResult result;
        if (OperatingSystem.IsWindows())
        {
            result = await RunAsync("powershell.exe", BuildWindowsArguments(
                Path.GetFullPath(sourcePath), printer?.Name, copies), cancellationToken);
        }
        else
        {
            result = await RunAsync("lp", BuildUnixArguments(
                Path.GetFullPath(sourcePath), printer?.Name, copies, pageSize, landscape), cancellationToken);
        }

        if (!result.Started)
        {
            return NativePrintResult.Failure(result.ErrorMessage);
        }
        if (result.ExitCode != 0)
        {
            var details = string.IsNullOrWhiteSpace(result.StandardError)
                ? $"The native print command exited with code {result.ExitCode}."
                : result.StandardError.Trim();
            return NativePrintResult.Failure(details);
        }

        return NativePrintResult.Success($"Submitted {copies} cop{(copies == 1 ? "y" : "ies")} to " +
                                         (printer?.Name ?? "the system default printer") + ".");
    }

    public static IReadOnlyList<string> BuildUnixArguments(
        string sourcePath, string printerName, int copies, string pageSize, bool landscape)
    {
        var arguments = new List<string>();
        if (!string.IsNullOrWhiteSpace(printerName))
        {
            arguments.Add("-d");
            arguments.Add(printerName);
        }
        arguments.Add("-n");
        arguments.Add(copies.ToString(System.Globalization.CultureInfo.InvariantCulture));
        arguments.Add("-o");
        arguments.Add($"media={pageSize}");
        arguments.Add("-o");
        arguments.Add($"orientation-requested={(landscape ? 4 : 3)}");
        arguments.Add("--");
        arguments.Add(sourcePath);
        return arguments;
    }

    public static IReadOnlyList<string> BuildWindowsArguments(
        string sourcePath, string printerName, int copies)
    {
        var escapedPath = EscapePowerShellLiteral(sourcePath);
        var escapedPrinter = EscapePowerShellLiteral(printerName ?? string.Empty);
        var verb = string.IsNullOrWhiteSpace(printerName) ? "Print" : "PrintTo";
        var printerArgument = string.IsNullOrWhiteSpace(printerName)
            ? string.Empty
            : $" -ArgumentList '\"{escapedPrinter}\"'";
        var script = "$ErrorActionPreference='Stop'; " +
                     $"1..{copies} | ForEach-Object {{ " +
                     $"$p=Start-Process -FilePath '{escapedPath}' -Verb {verb}{printerArgument} -PassThru; " +
                     "$p.WaitForExit() }";
        return new[] {"-NoProfile", "-NonInteractive", "-Command", script};
    }

    public static IReadOnlyList<NativePrinter> ParseWindowsPrinters(string output) =>
        SplitLines(output)
            .Select(line => line.Split('\t', 2))
            .Where(parts => parts.Length == 2 && !string.IsNullOrWhiteSpace(parts[1]))
            .Select(parts => new NativePrinter(parts[1].Trim(), parts[0].Trim() == "1"))
            .OrderByDescending(printer => printer.IsDefault)
            .ThenBy(printer => printer.Name, StringComparer.OrdinalIgnoreCase)
            .ToArray();

    public static IReadOnlyList<NativePrinter> ParseUnixPrinters(string queuesOutput, string defaultOutput)
    {
        const string defaultPrefix = "system default destination:";
        var defaultName = SplitLines(defaultOutput)
            .Select(line => line.Trim())
            .Where(line => line.StartsWith(defaultPrefix, StringComparison.OrdinalIgnoreCase))
            .Select(line => line[defaultPrefix.Length..].Trim())
            .FirstOrDefault();

        return SplitLines(queuesOutput)
            .Select(line => line.Trim())
            .Where(line => line.Length > 0)
            .Select(line => line.Split((char[]) null, StringSplitOptions.RemoveEmptyEntries).FirstOrDefault())
            .Where(name => !string.IsNullOrWhiteSpace(name))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Select(name => new NativePrinter(name, string.Equals(name, defaultName, StringComparison.OrdinalIgnoreCase)))
            .OrderByDescending(printer => printer.IsDefault)
            .ThenBy(printer => printer.Name, StringComparer.OrdinalIgnoreCase)
            .ToArray();
    }

    private static IEnumerable<string> SplitLines(string text) =>
        (text ?? string.Empty).Split(new[] {"\r\n", "\n", "\r"}, StringSplitOptions.RemoveEmptyEntries);

    private static string EscapePowerShellLiteral(string value) => (value ?? string.Empty).Replace("'", "''");

    private static async Task<ProcessResult> RunAsync(
        string fileName, IEnumerable<string> arguments, CancellationToken cancellationToken)
    {
        try
        {
            using var process = new Process
            {
                StartInfo = new ProcessStartInfo
                {
                    FileName = fileName,
                    UseShellExecute = false,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    CreateNoWindow = true
                }
            };
            foreach (var argument in arguments)
            {
                process.StartInfo.ArgumentList.Add(argument);
            }

            if (!process.Start())
            {
                return ProcessResult.NotStarted($"Unable to start the native print command '{fileName}'.");
            }

            var outputTask = process.StandardOutput.ReadToEndAsync(cancellationToken);
            var errorTask = process.StandardError.ReadToEndAsync(cancellationToken);
            await process.WaitForExitAsync(cancellationToken);
            return ProcessResult.Completed(process.ExitCode, await outputTask, await errorTask);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception exception)
        {
            return ProcessResult.NotStarted(
                $"Native printing is unavailable because '{fileName}' could not be started: {exception.Message}");
        }
    }

    private sealed class ProcessResult
    {
        public bool Started { get; private init; }
        public int ExitCode { get; private init; }
        public string StandardOutput { get; private init; }
        public string StandardError { get; private init; }
        public string ErrorMessage { get; private init; }

        public static ProcessResult Completed(int exitCode, string output, string error) => new()
        {
            Started = true,
            ExitCode = exitCode,
            StandardOutput = output ?? string.Empty,
            StandardError = error ?? string.Empty,
            ErrorMessage = string.Empty
        };

        public static ProcessResult NotStarted(string message) => new()
        {
            Started = false,
            ExitCode = -1,
            StandardOutput = string.Empty,
            StandardError = string.Empty,
            ErrorMessage = message
        };
    }
}

public enum DirectoryPrintSortOrder
{
    Name,
    Extension,
    Size,
    Modified,
    Created,
    Accessed,
    Attributes,
    NameLength
}

public enum DirectoryPrintDateFormat
{
    IsoLocal,
    LocalShort,
    DateOnly,
    UtcIso
}

public enum DirectoryPrintOutputFormat
{
    TabDelimited,
    Csv,
    SemicolonDelimited
}

public sealed record DirectoryPrintOptions(
    bool IncludeFiles = true,
    bool IncludeDirectories = true,
    bool IncludeHidden = true,
    bool IncludeModified = true,
    bool IncludeSize = true,
    DirectoryPrintSortOrder SortOrder = DirectoryPrintSortOrder.Name,
    bool SortDescending = false,
    bool DirectoriesFirst = true,
    bool ShowFullPaths = false,
    bool IncludeAttributes = false,
    string NameMask = "*.*",
    bool SeparateExtension = false,
    bool IncludeCreated = false,
    bool IncludeAccessed = false,
    bool HumanReadableSizes = false,
    DirectoryPrintDateFormat DateFormat = DirectoryPrintDateFormat.IsoLocal,
    bool IncludeSystem = true,
    int MaximumEntries = 100000,
    bool CaseSensitiveSort = false,
    int MaximumDepth = 100,
    bool IncludeDirectoryHeadings = false,
    bool IncludeSummary = false,
    long MinimumFileSize = 0,
    long? MaximumFileSize = null,
    DirectoryPrintOutputFormat OutputFormat = DirectoryPrintOutputFormat.TabDelimited);

public static class DirectoryPrintDocument
{
    public static string Build(
        string rootDirectory, bool recursive, int maximumEntries = 100000, DirectoryPrintOptions options = null)
    {
        if (string.IsNullOrWhiteSpace(rootDirectory) || !Directory.Exists(rootDirectory))
        {
            throw new DirectoryNotFoundException(rootDirectory);
        }
        if (maximumEntries < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(maximumEntries));
        }

        options ??= new DirectoryPrintOptions();
        if (options.MaximumEntries < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(options.MaximumEntries));
        }
        if (options.MaximumDepth < 0 || options.MinimumFileSize < 0 ||
            options.MaximumFileSize is < 0 || options.MaximumFileSize < options.MinimumFileSize)
        {
            throw new ArgumentOutOfRangeException(nameof(options), "Depth and size filter bounds must be non-negative and ordered.");
        }
        if (!Enum.IsDefined(options.SortOrder) || !Enum.IsDefined(options.DateFormat) ||
            !Enum.IsDefined(options.OutputFormat))
        {
            throw new ArgumentOutOfRangeException(nameof(options), "Print options contain an unsupported format or sort order.");
        }
        maximumEntries = Math.Min(maximumEntries, options.MaximumEntries);
        var nameFilter = new FileNameFilter(options.NameMask);
        var root = Path.GetFullPath(rootDirectory);
        var columns = new List<string>();
        if (options.IncludeModified) columns.Add("Modified");
        if (options.IncludeCreated) columns.Add("Created");
        if (options.IncludeAccessed) columns.Add("Accessed");
        if (options.IncludeSize) columns.Add("Size");
        if (options.IncludeAttributes) columns.Add("Attributes");
        columns.Add("Name");
        if (options.SeparateExtension) columns.Add("Extension");
        var report = new StringBuilder()
            .AppendLine($"Directory listing: {root}")
            .AppendLine($"Generated: {DateTimeOffset.Now:yyyy-MM-dd HH:mm:ss zzz}")
            .AppendLine($"Mode: {(recursive ? "including subdirectories" : "current directory")}")
            .AppendLine()
            .AppendLine(JoinFields(columns, options.OutputFormat));
        var pending = new Queue<(string Path, int Depth)>();
        pending.Enqueue((root, 0));
        var entriesProcessed = 0;
        var filesListed = 0;
        var directoriesListed = 0;
        long totalFileBytes = 0;
        var depthLimitReached = false;
        var safetyLimitReached = false;

        while (pending.Count > 0 && !safetyLimitReached)
        {
            var (directory, depth) = pending.Dequeue();
            if (options.IncludeDirectoryHeadings && depth > 0)
            {
                report.AppendLine().AppendLine($"[{Path.GetRelativePath(root, directory)}]");
            }
            string[] entries;
            try
            {
                entries = SortEntries(Directory.EnumerateFileSystemEntries(directory), options);
            }
            catch (Exception exception)
            {
                report.AppendLine(FormatError(Path.GetRelativePath(root, directory), exception.Message, options));
                continue;
            }

            foreach (var path in entries)
            {
                if (entriesProcessed >= maximumEntries)
                {
                    safetyLimitReached = true;
                    break;
                }
                entriesProcessed++;

                var relativePath = options.ShowFullPaths ? Path.GetFullPath(path) : Path.GetRelativePath(root, path);
                try
                {
                    var attributes = File.GetAttributes(path);
                    var isDirectory = (attributes & FileAttributes.Directory) != 0;
                    var isHidden = (attributes & FileAttributes.Hidden) != 0 ||
                                   Path.GetFileName(path).StartsWith(".", StringComparison.Ordinal);
                    var isSystem = (attributes & FileAttributes.System) != 0;
                    if (!options.IncludeHidden && isHidden || !options.IncludeSystem && isSystem)
                    {
                        continue;
                    }

                    var matchesMask = nameFilter.IsMatch(Path.GetFileName(path));
                    if (isDirectory)
                    {
                        var info = new DirectoryInfo(path);
                        if (options.IncludeDirectories && matchesMask)
                        {
                            report.AppendLine(FormatEntry(
                                info.LastWriteTime, "<DIR>", relativePath, options, attributes, isDirectory: true,
                                created: info.CreationTime, accessed: info.LastAccessTime));
                            directoriesListed++;
                        }
                        if (recursive && (attributes & FileAttributes.ReparsePoint) == 0)
                        {
                            if (depth < options.MaximumDepth)
                            {
                                pending.Enqueue((path, depth + 1));
                            }
                            else
                            {
                                depthLimitReached = true;
                            }
                        }
                    }
                    else if (options.IncludeFiles && matchesMask)
                    {
                        var info = new FileInfo(path);
                        if (info.Length < options.MinimumFileSize ||
                            options.MaximumFileSize.HasValue && info.Length > options.MaximumFileSize.Value)
                        {
                            continue;
                        }

                        report.AppendLine(FormatEntry(
                            info.LastWriteTime, FormatSize(info.Length, options.HumanReadableSizes), relativePath, options, attributes,
                            created: info.CreationTime, accessed: info.LastAccessTime));
                        filesListed++;
                        totalFileBytes += info.Length;
                    }
                }
                catch (Exception exception)
                {
                    report.AppendLine(FormatError(relativePath, exception.Message, options));
                }
            }
        }

        if (safetyLimitReached)
        {
            report.AppendLine($"\nListing stopped at the safety limit of {maximumEntries:N0} entries.");
        }
        if (depthLimitReached)
        {
            report.AppendLine($"\nListing stopped at the maximum depth of {options.MaximumDepth}.");
        }
        if (options.IncludeSummary)
        {
            report.AppendLine().AppendLine("Summary")
                .AppendLine($"Files: {filesListed:N0}")
                .AppendLine($"Directories: {directoriesListed:N0}")
                .AppendLine($"File bytes: {totalFileBytes:N0}");
        }
        return report.ToString();
    }

    public static StringComparer GetNameComparer(bool caseSensitive) =>
        caseSensitive ? StringComparer.Ordinal : StringComparer.OrdinalIgnoreCase;

    private static string[] SortEntries(IEnumerable<string> paths, DirectoryPrintOptions options)
    {
        var entries = paths.ToArray();
        var nameComparer = GetNameComparer(options.CaseSensitiveSort);
        IOrderedEnumerable<string> sorted = entries.OrderBy(path =>
            options.DirectoriesFirst && IsDirectory(path) ? 0 : 1);
        var descending = options.SortDescending;
        sorted = options.SortOrder switch
        {
            DirectoryPrintSortOrder.Extension => descending
                ? sorted.ThenByDescending(Path.GetExtension, nameComparer)
                : sorted.ThenBy(Path.GetExtension, nameComparer),
            DirectoryPrintSortOrder.Size => descending
                ? sorted.ThenByDescending(GetEntrySize)
                : sorted.ThenBy(GetEntrySize),
            DirectoryPrintSortOrder.Modified => descending
                ? sorted.ThenByDescending(GetEntryModified)
                : sorted.ThenBy(GetEntryModified),
            DirectoryPrintSortOrder.Created => descending
                ? sorted.ThenByDescending(GetEntryCreated)
                : sorted.ThenBy(GetEntryCreated),
            DirectoryPrintSortOrder.Accessed => descending
                ? sorted.ThenByDescending(GetEntryAccessed)
                : sorted.ThenBy(GetEntryAccessed),
            DirectoryPrintSortOrder.Attributes => descending
                ? sorted.ThenByDescending(GetAttributeSortKey, nameComparer)
                : sorted.ThenBy(GetAttributeSortKey, nameComparer),
            DirectoryPrintSortOrder.NameLength => descending
                ? sorted.ThenByDescending(path => Path.GetFileName(path).Length)
                : sorted.ThenBy(path => Path.GetFileName(path).Length),
            _ => descending
                ? sorted.ThenByDescending(Path.GetFileName, nameComparer)
                : sorted.ThenBy(Path.GetFileName, nameComparer)
        };
        return sorted.ThenBy(Path.GetFileName, nameComparer)
            .ThenBy(Path.GetFileName, StringComparer.Ordinal).ToArray();
    }

    private static bool IsDirectory(string path)
    {
        try { return (File.GetAttributes(path) & FileAttributes.Directory) != 0; }
        catch (IOException) { return false; }
        catch (UnauthorizedAccessException) { return false; }
    }

    private static long GetEntrySize(string path)
    {
        try { return File.Exists(path) ? new FileInfo(path).Length : -1; }
        catch (IOException) { return -1; }
        catch (UnauthorizedAccessException) { return -1; }
    }

    private static DateTime GetEntryModified(string path)
    {
        try { return File.GetLastWriteTimeUtc(path); }
        catch (IOException) { return DateTime.MinValue; }
        catch (UnauthorizedAccessException) { return DateTime.MinValue; }
    }

    private static DateTime GetEntryCreated(string path)
    {
        try { return File.GetCreationTimeUtc(path); }
        catch (IOException) { return DateTime.MinValue; }
        catch (UnauthorizedAccessException) { return DateTime.MinValue; }
    }

    private static DateTime GetEntryAccessed(string path)
    {
        try { return File.GetLastAccessTimeUtc(path); }
        catch (IOException) { return DateTime.MinValue; }
        catch (UnauthorizedAccessException) { return DateTime.MinValue; }
    }

    private static string GetAttributeSortKey(string path)
    {
        try { return FormatAttributes(File.GetAttributes(path)); }
        catch (IOException) { return string.Empty; }
        catch (UnauthorizedAccessException) { return string.Empty; }
    }

    private static string FormatEntry(DateTime modified, string size, string name,
        DirectoryPrintOptions options, FileAttributes attributes, bool isDirectory = false,
        DateTime created = default, DateTime accessed = default)
    {
        var values = new List<string>();
        if (options.IncludeModified) values.Add(FormatDate(modified, options.DateFormat));
        if (options.IncludeCreated) values.Add(FormatDate(created, options.DateFormat));
        if (options.IncludeAccessed) values.Add(FormatDate(accessed, options.DateFormat));
        if (options.IncludeSize) values.Add(size);
        if (options.IncludeAttributes) values.Add(FormatAttributes(attributes));
        if (options.SeparateExtension && !isDirectory)
        {
            var directory = Path.GetDirectoryName(name);
            var fileName = Path.GetFileName(name);
            values.Add(Path.Combine(directory ?? string.Empty, Path.GetFileNameWithoutExtension(fileName)));
            values.Add(Path.GetExtension(fileName).TrimStart('.'));
        }
        else
        {
            values.Add(name);
            if (options.SeparateExtension) values.Add(string.Empty);
        }
        return JoinFields(values, options.OutputFormat);
    }

    private static string FormatDate(DateTime value, DirectoryPrintDateFormat format) => format switch
    {
        DirectoryPrintDateFormat.LocalShort => value.ToString("g"),
        DirectoryPrintDateFormat.DateOnly => value.ToString("d"),
        DirectoryPrintDateFormat.UtcIso => value.ToUniversalTime().ToString("yyyy-MM-dd'T'HH:mm:ss'Z'"),
        _ => value.ToString("yyyy-MM-dd HH:mm:ss")
    };

    public static string EscapeCsvField(string value, char delimiter = ',')
    {
        value ??= string.Empty;
        return value.IndexOfAny(new[] {delimiter, '"', '\r', '\n'}) >= 0
            ? "\"" + value.Replace("\"", "\"\"") + "\""
            : value;
    }

    private static string JoinFields(IEnumerable<string> fields, DirectoryPrintOutputFormat format)
    {
        var delimiter = format switch
        {
            DirectoryPrintOutputFormat.Csv => ',',
            DirectoryPrintOutputFormat.SemicolonDelimited => ';',
            _ => '\t'
        };
        return string.Join(delimiter, fields.Select(field => EscapeCsvField(field, delimiter)));
    }

    private static string FormatSize(long size, bool humanReadable)
    {
        if (!humanReadable) return size.ToString(System.Globalization.CultureInfo.InvariantCulture);
        var value = (double)size;
        var units = new[] {"B", "KiB", "MiB", "GiB", "TiB"};
        var unit = 0;
        while (value >= 1024 && unit < units.Length - 1)
        {
            value /= 1024;
            unit++;
        }

        return unit == 0 ? $"{size} B" : $"{value:0.##} {units[unit]}";
    }

    private static string FormatAttributes(FileAttributes attributes)
    {
        var values = new StringBuilder(4);
        values.Append((attributes & FileAttributes.ReadOnly) != 0 ? 'R' : '-');
        values.Append((attributes & FileAttributes.Hidden) != 0 ? 'H' : '-');
        values.Append((attributes & FileAttributes.System) != 0 ? 'S' : '-');
        values.Append((attributes & FileAttributes.Archive) != 0 ? 'A' : '-');
        return values.ToString();
    }

    private static string FormatError(string path, string message, DirectoryPrintOptions options)
    {
        var values = new List<string>();
        if (options.IncludeModified) values.Add(string.Empty);
        if (options.IncludeCreated) values.Add(string.Empty);
        if (options.IncludeAccessed) values.Add(string.Empty);
        if (options.IncludeSize) values.Add("ERROR");
        if (options.IncludeAttributes) values.Add(string.Empty);
        values.Add($"{path}: {message}");
        if (options.SeparateExtension) values.Add(string.Empty);
        return JoinFields(values, options.OutputFormat);
    }
}
