using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using RikerCommander.DataAccess.Models;
using RikerCommander.DataAccess.UnitOfWork;
using RikerCommander.Services.Abstractions;
using RikerCommander.Services.Environment.Enums;
using RikerCommander.Services.Environment.Interfaces;

namespace RikerCommander.Services;

public sealed class TextEditorService : ITextEditorService
{
    private const string SettingsId = "TextEditorSettings";
    private readonly IUnitOfWorkFactory _unitOfWorkFactory;
    private readonly IPlatformService _platformService;
    private readonly IFileService _fileService;
    private readonly Action<ProcessStartInfo> _startProcess;

    public TextEditorService(
        IUnitOfWorkFactory unitOfWorkFactory,
        IPlatformService platformService,
        IFileService fileService,
        Action<ProcessStartInfo> startProcess = null)
    {
        _unitOfWorkFactory = unitOfWorkFactory;
        _platformService = platformService;
        _fileService = fileService;
        _startProcess = startProcess ?? StartProcess;
    }

    public string GetExecutable() => LoadSettings().Executable ?? string.Empty;

    public IReadOnlyDictionary<string, string> GetExtensionEditors() =>
        new Dictionary<string, string>(LoadSettings().ExtensionEditors ?? new(), StringComparer.OrdinalIgnoreCase);

    public void SetExecutable(string executable) => SaveSettings(executable, GetExtensionEditors());

    public void SaveSettings(string executable, IReadOnlyDictionary<string, string> extensionEditors)
    {
        var normalized = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var (extension, editor) in extensionEditors)
        {
            if (string.IsNullOrWhiteSpace(extension))
            {
                throw new ArgumentException("Enter an extension for each editor or remove the empty row.");
            }
            var key = extension.Trim();
            if (key.StartsWith("*."))
            {
                key = key[1..];
            }
            if (!key.StartsWith('.'))
            {
                key = "." + key;
            }
            if (key.Length == 1 || key[1..].Any(character =>
                    char.IsWhiteSpace(character) || ".*?\\/|;:\"<>".Contains(character)))
            {
                throw new ArgumentException($"Invalid extension '{extension}'. Enter one extension per row, such as .txt.");
            }
            if (string.IsNullOrWhiteSpace(editor))
            {
                throw new ArgumentException($"Configure an editor for '{extension}' or remove the row.");
            }
            if (!normalized.TryAdd(key.ToLowerInvariant(), editor.Trim()))
            {
                throw new ArgumentException($"An editor is already configured for '{key}'.");
            }
        }

        using var uow = _unitOfWorkFactory.Create();
        uow.GetRepository<TextEditorSettings>().Upsert(SettingsId, new TextEditorSettings
        {
            Executable = executable?.Trim() ?? string.Empty,
            ExtensionEditors = normalized
        });
    }

    public void OpenFiles(IEnumerable<string> paths)
    {
        var files = GetFiles(paths);
        if (files.Length == 0)
        {
            return;
        }

        var settings = LoadSettings();
        var editors = new Dictionary<string, string>(settings.ExtensionEditors ?? new(), StringComparer.OrdinalIgnoreCase);
        foreach (var file in files)
        {
            var executable = editors.TryGetValue(Path.GetExtension(file), out var editor)
                ? editor : settings.Executable;
            if (!string.IsNullOrWhiteSpace(executable))
            {
                OpenInEditor(file, executable.Trim());
            }
            else
            {
                OpenInDefaultEditor(file);
            }
        }
    }

    public void OpenAssociatedFiles(IEnumerable<string> paths)
    {
        foreach (var file in GetFiles(paths))
        {
            _startProcess(new ProcessStartInfo(file)
            {
                UseShellExecute = true,
                WorkingDirectory = Path.GetDirectoryName(file)
            });
        }
    }

    private string[] GetFiles(IEnumerable<string> paths) =>
        paths.Where(path => !string.IsNullOrWhiteSpace(path) && _fileService.CheckIfExists(path))
            .Select(Path.GetFullPath).ToArray();

    private TextEditorSettings LoadSettings()
    {
        using var uow = _unitOfWorkFactory.Create();
        return uow.GetRepository<TextEditorSettings>().GetById(SettingsId) ?? new TextEditorSettings();
    }

    private void OpenInEditor(string file, string executable)
    {
        var startInfo = new ProcessStartInfo(executable)
        {
            UseShellExecute = false,
            WorkingDirectory = Path.GetDirectoryName(file)
        };
        startInfo.ArgumentList.Add(file);
        _startProcess(startInfo);
    }

    private void OpenInDefaultEditor(string file)
    {
        Win32Exception missingEditor = null;
        foreach (var executable in GetDefaultEditors())
        {
            try
            {
                OpenInEditor(file, executable);
                return;
            }
            catch (Win32Exception exception) when (exception.NativeErrorCode is 2 or 3)
            {
                missingEditor = exception;
            }
        }
        throw new InvalidOperationException(
            "No default text editor was found. Install Notepad++ (Windows) or gedit/kate (Linux/macOS), or configure an executable in Settings > Editor.",
            missingEditor);
    }

    private IEnumerable<string> GetDefaultEditors()
    {
        switch (_platformService.GetPlatform())
        {
            case Platform.Windows:
                yield return "notepad++.exe";
                foreach (var folder in new[] { System.Environment.SpecialFolder.ProgramFiles, System.Environment.SpecialFolder.ProgramFilesX86 })
                {
                    var directory = System.Environment.GetFolderPath(folder);
                    if (!string.IsNullOrEmpty(directory))
                    {
                        yield return Path.Combine(directory, "Notepad++", "notepad++.exe");
                    }
                }
                break;
            case Platform.Linux:
            case Platform.MacOs:
                yield return "gedit";
                yield return "kate";
                break;
            default:
                throw new InvalidOperationException("Configure a text editor executable in Settings > Editor before using Edit on this platform.");
        }
    }

    private static void StartProcess(ProcessStartInfo startInfo)
    {
        using var process = Process.Start(startInfo);
        // A desktop association can reuse an existing application without returning a process.
        if (process is null && !startInfo.UseShellExecute)
        {
            throw new InvalidOperationException($"Unable to start text editor '{startInfo.FileName}'.");
        }
    }
}
