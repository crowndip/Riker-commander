using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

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

public static class DirectoryPrintDocument
{
    public static string Build(string rootDirectory, bool recursive, int maximumEntries = 100000)
    {
        if (string.IsNullOrWhiteSpace(rootDirectory) || !Directory.Exists(rootDirectory))
        {
            throw new DirectoryNotFoundException(rootDirectory);
        }
        if (maximumEntries < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(maximumEntries));
        }

        var root = Path.GetFullPath(rootDirectory);
        var report = new StringBuilder()
            .AppendLine($"Directory listing: {root}")
            .AppendLine($"Generated: {DateTimeOffset.Now:yyyy-MM-dd HH:mm:ss zzz}")
            .AppendLine($"Mode: {(recursive ? "including subdirectories" : "current directory")}")
            .AppendLine()
            .AppendLine("Modified\tSize\tName");
        var pending = new Queue<string>();
        pending.Enqueue(root);
        var entriesWritten = 0;

        while (pending.Count > 0 && entriesWritten < maximumEntries)
        {
            var directory = pending.Dequeue();
            string[] entries;
            try
            {
                entries = Directory.EnumerateFileSystemEntries(directory)
                    .OrderBy(path => path, StringComparer.OrdinalIgnoreCase)
                    .ToArray();
            }
            catch (Exception exception)
            {
                report.AppendLine($"ERROR\t\t{Path.GetRelativePath(root, directory)}: {exception.Message}");
                continue;
            }

            foreach (var path in entries)
            {
                if (entriesWritten++ >= maximumEntries)
                {
                    break;
                }

                var relativePath = Path.GetRelativePath(root, path);
                try
                {
                    var attributes = File.GetAttributes(path);
                    if ((attributes & FileAttributes.Directory) != 0)
                    {
                        var info = new DirectoryInfo(path);
                        report.AppendLine($"{info.LastWriteTime:yyyy-MM-dd HH:mm:ss}\t<DIR>\t{relativePath}");
                        if (recursive && (attributes & FileAttributes.ReparsePoint) == 0)
                        {
                            pending.Enqueue(path);
                        }
                    }
                    else
                    {
                        var info = new FileInfo(path);
                        report.AppendLine($"{info.LastWriteTime:yyyy-MM-dd HH:mm:ss}\t{info.Length}\t{relativePath}");
                    }
                }
                catch (Exception exception)
                {
                    report.AppendLine($"ERROR\t\t{relativePath}: {exception.Message}");
                }
            }
        }

        if (entriesWritten >= maximumEntries)
        {
            report.AppendLine($"\nListing stopped at the safety limit of {maximumEntries:N0} entries.");
        }
        return report.ToString();
    }
}
