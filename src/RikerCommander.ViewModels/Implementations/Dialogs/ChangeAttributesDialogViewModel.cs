using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows.Input;
using RikerCommander.ViewModels.Implementations.Dialogs.NavigationParameters;
using RikerCommander.ViewModels.Implementations.Dialogs.Results;
using ReactiveUI.Reactive;
using ReactiveUI.SourceGenerators;

namespace RikerCommander.ViewModels.Implementations.Dialogs;

public sealed partial class ChangeAttributesDialogViewModel :
    ParameterizedDialogViewModelBase<ChangeAttributesDialogResult, ChangeAttributesNavigationParameter>
{
    private IReadOnlyList<string> _paths = Array.Empty<string>();

    [Reactive] private string _readOnlyAction = "Unchanged";
    [Reactive] private string _hiddenAction = "Unchanged";
    [Reactive] private string _systemAction = "Unchanged";
    [Reactive] private string _archiveAction = "Unchanged";
    [Reactive] private string _modifiedTime = string.Empty;
    [Reactive] private string _validationMessage = string.Empty;
    [Reactive] private bool _includeSubdirectories;

    public IReadOnlyList<string> AttributeActions { get; } = new[] {"Unchanged", "Set", "Clear"};

    public int SelectedCount => _paths.Count;

    public string SelectionSummary => SelectedCount == 1
        ? _paths[0]
        : $"{SelectedCount} selected items";

    public ICommand ApplyCommand { get; }

    public ChangeAttributesDialogViewModel()
    {
        ApplyCommand = ReactiveCommand.Create(Apply);
    }

    public override void Activate(ChangeAttributesNavigationParameter parameter)
    {
        _paths = parameter?.Paths?.Where(path => !string.IsNullOrWhiteSpace(path)).ToArray()
                 ?? Array.Empty<string>();
        this.RaisePropertyChanged(nameof(SelectedCount));
        this.RaisePropertyChanged(nameof(SelectionSummary));
    }

    private void Apply()
    {
        if (_paths.Count == 0)
        {
            Close(new ChangeAttributesDialogResult("No files or directories were selected.", 0));
            return;
        }

        DateTime? modifiedTime = null;
        if (!string.IsNullOrWhiteSpace(ModifiedTime))
        {
            if (!DateTime.TryParseExact(ModifiedTime.Trim(), "yyyy-MM-dd HH:mm:ss",
                    System.Globalization.CultureInfo.InvariantCulture,
                    System.Globalization.DateTimeStyles.AssumeLocal, out var parsed))
            {
                ValidationMessage = "Enter the modified time as yyyy-MM-dd HH:mm:ss, or leave it blank.";
                return;
            }

            modifiedTime = parsed;
        }

        ValidationMessage = string.Empty;
        var report = new StringBuilder();
        var changedCount = 0;
        foreach (var selectedPath in _paths)
        {
            foreach (var path in GetPathsToChange(selectedPath, report).Reverse())
            {
                try
                {
                    var existing = File.GetAttributes(path);
                    const FileAttributes managed = FileAttributes.ReadOnly | FileAttributes.Hidden |
                                                   FileAttributes.System | FileAttributes.Archive;
                    var updated = existing & ~managed;
                    updated |= GetUpdatedAttribute(existing, FileAttributes.ReadOnly, ReadOnlyAction);
                    updated |= GetUpdatedAttribute(existing, FileAttributes.Hidden, HiddenAction);
                    updated |= GetUpdatedAttribute(existing, FileAttributes.System, SystemAction);
                    updated |= GetUpdatedAttribute(existing, FileAttributes.Archive, ArchiveAction);
                    if (updated == 0)
                    {
                        updated = FileAttributes.Normal;
                    }

                    var changed = updated != existing;
                    if (changed)
                    {
                        File.SetAttributes(path, updated);
                    }

                    if (modifiedTime.HasValue)
                    {
                        var currentModifiedTime = (existing & FileAttributes.Directory) != 0
                            ? Directory.GetLastWriteTime(path)
                            : File.GetLastWriteTime(path);
                        if (currentModifiedTime != modifiedTime.Value)
                        {
                            if ((existing & FileAttributes.Directory) != 0)
                            {
                                Directory.SetLastWriteTime(path, modifiedTime.Value);
                            }
                            else
                            {
                                File.SetLastWriteTime(path, modifiedTime.Value);
                            }

                            changed = true;
                        }
                    }

                    if (changed)
                    {
                        changedCount++;
                    }
                    report.AppendLine($"{(changed ? "OK" : "UNCHANGED")}\t{path}");
                }
                catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or
                                                   System.Security.SecurityException or ArgumentException or
                                                   NotSupportedException)
                {
                    report.AppendLine($"ERROR\t{path}\t{exception.Message}");
                }
            }
        }

        Close(new ChangeAttributesDialogResult(report.ToString(), changedCount));
    }

    private IEnumerable<string> GetPathsToChange(string selectedPath, StringBuilder report)
    {
        if (!File.Exists(selectedPath) && !Directory.Exists(selectedPath))
        {
            report.AppendLine($"ERROR\t{selectedPath}\tThe path no longer exists.");
            return Array.Empty<string>();
        }

        var result = new List<string> {selectedPath};
        if (!IncludeSubdirectories || !Directory.Exists(selectedPath))
        {
            return result;
        }

        var pending = new Stack<string>();
        pending.Push(selectedPath);
        while (pending.Count > 0)
        {
            var directory = pending.Pop();
            try
            {
                foreach (var child in Directory.EnumerateFileSystemEntries(directory))
                {
                    result.Add(child);
                    try
                    {
                        var attributes = File.GetAttributes(child);
                        if ((attributes & (FileAttributes.Directory | FileAttributes.ReparsePoint)) ==
                            FileAttributes.Directory)
                        {
                            pending.Push(child);
                        }
                    }
                    catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or
                                                       System.Security.SecurityException or ArgumentException or
                                                       NotSupportedException)
                    {
                        report.AppendLine($"ERROR\t{child}\t{exception.Message}");
                    }
                }
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or
                                               System.Security.SecurityException or ArgumentException or
                                               NotSupportedException)
            {
                report.AppendLine($"ERROR\t{directory}\t{exception.Message}");
            }
        }

        return result;
    }

    private static FileAttributes GetUpdatedAttribute(
        FileAttributes existing,
        FileAttributes attribute,
        string action) => action switch
    {
        "Set" => attribute,
        "Clear" => 0,
        _ => existing & attribute
    };
}
