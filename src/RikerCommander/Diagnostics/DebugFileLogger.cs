using System;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Threading;

namespace RikerCommander.Diagnostics;

/// <summary>
/// Last-resort diagnostics writer. It deliberately has no dependency on the DI container or
/// Serilog so startup, dispatcher, and shutdown failures can still be captured.
/// </summary>
internal static class DebugFileLogger
{
    private const long MaximumFileSize = 5 * 1024 * 1024;
    private static readonly object SyncRoot = new();

    public static string LogPath { get; } = CreateLogPath();

    public static void WriteSessionStart()
        => WriteText($"Session started. Version={typeof(DebugFileLogger).Assembly.GetName().Version}; " +
                     $"OS={Environment.OSVersion}; Runtime={Environment.Version}");

    public static void WriteException(Exception exception, string context, bool isTerminating = false)
    {
        if (exception is null)
        {
            return;
        }

        var builder = new StringBuilder(2048);
        builder.AppendLine($"Context: {context}");
        builder.AppendLine($"Terminating: {isTerminating}");
        builder.AppendLine($"Process: {Environment.ProcessId}; Thread: {Environment.CurrentManagedThreadId}");
        AppendException(builder, exception, 0);
        WriteText(builder.ToString());
    }

    private static void AppendException(StringBuilder builder, Exception exception, int depth)
    {
        var indent = new string(' ', depth * 2);
        builder.AppendLine($"{indent}{exception.GetType().FullName}: {exception.Message}");
        if (!string.IsNullOrWhiteSpace(exception.StackTrace))
        {
            builder.AppendLine(exception.StackTrace);
        }

        if (exception.InnerException is not null)
        {
            builder.AppendLine($"{indent}Inner exception:");
            AppendException(builder, exception.InnerException, depth + 1);
        }
    }

    private static void WriteText(string text)
    {
        try
        {
            lock (SyncRoot)
            {
                var directory = Path.GetDirectoryName(LogPath)!;
                Directory.CreateDirectory(directory);
                RotateIfNeeded();
                var entry = $"[{DateTimeOffset.Now:yyyy-MM-dd HH:mm:ss.fff zzz}] {text.TrimEnd()}" +
                            Environment.NewLine + Environment.NewLine;
                File.AppendAllText(LogPath, entry, Encoding.UTF8);
            }
        }
        catch (Exception writeException)
        {
            // Diagnostics must never bring down the application.
            Trace.WriteLine($"Unable to write Riker Commander diagnostics: {writeException}");
        }
    }

    private static void RotateIfNeeded()
    {
        if (!File.Exists(LogPath) || new FileInfo(LogPath).Length < MaximumFileSize)
        {
            return;
        }

        var archivePath = Path.Combine(
            Path.GetDirectoryName(LogPath)!,
            $"riker-commander-debug-{DateTime.Now:yyyyMMdd-HHmmss}.txt");
        File.Move(LogPath, archivePath, true);
    }

    private static string CreateLogPath()
    {
        var root = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        if (string.IsNullOrWhiteSpace(root))
        {
            root = Path.GetTempPath();
        }

        return Path.Combine(root, "RikerCommander", "Logs", "riker-commander-debug.txt");
    }
}