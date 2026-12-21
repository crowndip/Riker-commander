using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using RikerCommander.Services.Abstractions;

namespace RikerCommander.Services.AllPlatforms;

public enum EmailComposerPlatform
{
    Windows,
    Linux,
    MacOS
}

public sealed record EmailComposerCommand(string FileName, IReadOnlyList<string> Arguments);

public sealed class EmailComposerService : IEmailComposerService
{
    private const int MapSendMailDialog = 0x00000008;
    private const int MapUserAbort = 1;

    public async Task<bool> ComposeWithAttachmentsAsync(IReadOnlyCollection<string> attachmentPaths)
    {
        var paths = ValidateAttachments(attachmentPaths);
        if (OperatingSystem.IsWindows())
        {
            return await Task.Run(() => ComposeWithMapi(paths));
        }

        var platform = OperatingSystem.IsMacOS() ? EmailComposerPlatform.MacOS : EmailComposerPlatform.Linux;
        return await LaunchComposerAsync(CreateCommand(platform, paths));
    }

    public static EmailComposerCommand CreateCommand(
        EmailComposerPlatform platform,
        IReadOnlyCollection<string> attachmentPaths)
    {
        var paths = ValidateAttachments(attachmentPaths);
        return platform switch
        {
            EmailComposerPlatform.Linux => CreateLinuxCommand(paths),
            EmailComposerPlatform.MacOS => CreateMacCommand(paths),
            EmailComposerPlatform.Windows => throw new ArgumentException(
                "Windows uses Simple MAPI rather than an external email command.", nameof(platform)),
            _ => throw new ArgumentOutOfRangeException(nameof(platform), platform, null)
        };
    }

    private static string[] ValidateAttachments(IReadOnlyCollection<string> attachmentPaths)
    {
        ArgumentNullException.ThrowIfNull(attachmentPaths);
        if (attachmentPaths.Count == 0)
        {
            throw new InvalidDataException("Select at least one file to attach.");
        }

        var paths = attachmentPaths
            .Select(path =>
            {
                if (string.IsNullOrWhiteSpace(path))
                {
                    throw new InvalidDataException("An attachment path is empty.");
                }

                var fullPath = Path.GetFullPath(path);
                if (!File.Exists(fullPath))
                {
                    throw new FileNotFoundException("An attachment file does not exist.", fullPath);
                }

                return fullPath;
            })
            .Distinct(OperatingSystem.IsWindows() ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal)
            .ToArray();

        if (paths.Length == 0)
        {
            throw new InvalidDataException("Select at least one file to attach.");
        }

        return paths;
    }

    private static EmailComposerCommand CreateLinuxCommand(IReadOnlyList<string> paths)
    {
        var arguments = new List<string> {"--subject", "Files from Riker Commander"};
        foreach (var path in paths)
        {
            arguments.Add("--attach");
            arguments.Add(path);
        }

        return new EmailComposerCommand("xdg-email", arguments);
    }

    private static EmailComposerCommand CreateMacCommand(IReadOnlyList<string> paths)
    {
        const string script = "on run argv\n" +
                              "tell application \"Mail\"\n" +
                              "set newMessage to make new outgoing message with properties {subject:\"Files from Riker Commander\", content:\"\", visible:true}\n" +
                              "tell newMessage\n" +
                              "repeat with filePath in argv\n" +
                              "make new attachment with properties {file name:(POSIX file (filePath as text) as alias)} at after the last paragraph of the content\n" +
                              "end repeat\n" +
                              "end tell\n" +
                              "activate\n" +
                              "end tell\n" +
                              "end run";
        var arguments = new List<string> {"-e", script, "--"};
        arguments.AddRange(paths);
        return new EmailComposerCommand("osascript", arguments);
    }

    private static async Task<bool> LaunchComposerAsync(EmailComposerCommand command)
    {
        using var process = new Process
        {
            StartInfo = new ProcessStartInfo
            {
                FileName = command.FileName,
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                CreateNoWindow = true
            }
        };
        foreach (var argument in command.Arguments)
        {
            process.StartInfo.ArgumentList.Add(argument);
        }

        if (!process.Start())
        {
            throw new InvalidOperationException($"Unable to start '{command.FileName}'.");
        }

        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(30));
        var outputTask = process.StandardOutput.ReadToEndAsync(timeout.Token);
        var errorTask = process.StandardError.ReadToEndAsync(timeout.Token);
        try
        {
            await process.WaitForExitAsync(timeout.Token);
        }
        catch (OperationCanceledException)
        {
            process.Kill(entireProcessTree: true);
            throw new TimeoutException($"'{command.FileName}' did not start the email composer within 30 seconds.");
        }

        var output = await outputTask;
        var error = await errorTask;
        if (process.ExitCode == 0)
        {
            return true;
        }

        var detail = string.IsNullOrWhiteSpace(error) ? output.Trim() : error.Trim();
        throw new InvalidOperationException(string.IsNullOrWhiteSpace(detail)
            ? $"'{command.FileName}' exited with code {process.ExitCode}."
            : detail);
    }

    private static bool ComposeWithMapi(IReadOnlyList<string> paths)
    {
        var allocatedStrings = new List<IntPtr>();
        var descriptorsPointer = IntPtr.Zero;
        try
        {
            var descriptorSize = Marshal.SizeOf<MapiFileDescriptor>();
            descriptorsPointer = Marshal.AllocHGlobal(checked(descriptorSize * paths.Count));
            for (var index = 0; index < paths.Count; index++)
            {
                var pathPointer = Marshal.StringToHGlobalAnsi(paths[index]);
                allocatedStrings.Add(pathPointer);
                var descriptor = new MapiFileDescriptor
                {
                    Position = -1,
                    PathName = pathPointer
                };
                Marshal.StructureToPtr(descriptor,
                    IntPtr.Add(descriptorsPointer, checked(index * descriptorSize)), false);
            }

            var subjectPointer = Marshal.StringToHGlobalAnsi("Files from Riker Commander");
            var bodyPointer = Marshal.StringToHGlobalAnsi("Please see the attached files.");
            allocatedStrings.Add(subjectPointer);
            allocatedStrings.Add(bodyPointer);
            var message = new MapiMessage
            {
                Subject = subjectPointer,
                NoteText = bodyPointer,
                FileCount = paths.Count,
                Files = descriptorsPointer
            };

            var result = MapSendMail(IntPtr.Zero, IntPtr.Zero, ref message, MapSendMailDialog, 0);
            return result switch
            {
                0 => true,
                MapUserAbort => false,
                _ => throw new InvalidOperationException(
                    $"The default Windows mail client could not create the message (MAPI error {result}).")
            };
        }
        catch (DllNotFoundException exception)
        {
            throw new InvalidOperationException("Windows Simple MAPI is not available on this system.", exception);
        }
        catch (EntryPointNotFoundException exception)
        {
            throw new InvalidOperationException("The default Windows mail client does not provide Simple MAPI.", exception);
        }
        finally
        {
            foreach (var pointer in allocatedStrings)
            {
                Marshal.FreeHGlobal(pointer);
            }
            if (descriptorsPointer != IntPtr.Zero)
            {
                Marshal.FreeHGlobal(descriptorsPointer);
            }
        }
    }

    [DllImport("MAPI32.dll", EntryPoint = "MAPISendMail", CharSet = CharSet.Ansi)]
    private static extern int MapSendMail(
        IntPtr session,
        IntPtr parentWindow,
        ref MapiMessage message,
        int flags,
        int reserved);

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Ansi)]
    private struct MapiMessage
    {
        public IntPtr Reserved;
        public IntPtr Subject;
        public IntPtr NoteText;
        public IntPtr MessageType;
        public IntPtr DateReceived;
        public IntPtr ConversationId;
        public int Flags;
        public IntPtr Originator;
        public int RecipientCount;
        public IntPtr Recipients;
        public int FileCount;
        public IntPtr Files;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Ansi)]
    private struct MapiFileDescriptor
    {
        public int Reserved;
        public int Flags;
        public int Position;
        public IntPtr PathName;
        public IntPtr FileName;
        public IntPtr FileType;
    }
}
