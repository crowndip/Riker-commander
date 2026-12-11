using System;
using System.Collections.Generic;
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

    public string GetExecutable()
    {
        using var uow = _unitOfWorkFactory.Create();
        return uow.GetRepository<TextEditorSettings>().GetById(SettingsId)?.Executable ?? string.Empty;
    }

    public void SetExecutable(string executable)
    {
        using var uow = _unitOfWorkFactory.Create();
        uow.GetRepository<TextEditorSettings>().Upsert(SettingsId,
            new TextEditorSettings { Executable = executable?.Trim() ?? string.Empty });
    }

    public void OpenFiles(IEnumerable<string> paths)
    {
        var files = paths.Where(path => !string.IsNullOrWhiteSpace(path) && _fileService.CheckIfExists(path))
            .Select(Path.GetFullPath).ToArray();
        if (files.Length == 0)
        {
            return;
        }

        var executable = GetExecutable().Trim();
        if (string.IsNullOrEmpty(executable))
        {
            if (_platformService.GetPlatform() != Platform.Windows)
            {
                throw new InvalidOperationException("Configure a text editor executable in Settings > Editor before using Edit.");
            }
            executable = "notepad.exe";
        }

        foreach (var file in files)
        {
            var startInfo = new ProcessStartInfo(executable)
            {
                UseShellExecute = false,
                WorkingDirectory = Path.GetDirectoryName(file)
            };
            startInfo.ArgumentList.Add(file);
            _startProcess(startInfo);
        }
    }

    private static void StartProcess(ProcessStartInfo startInfo)
    {
        using var process = Process.Start(startInfo)
            ?? throw new InvalidOperationException($"Unable to start text editor '{startInfo.FileName}'.");
    }
}
