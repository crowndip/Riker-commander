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
    [Reactive] private string _compressedAction = "Unchanged";
    [Reactive] private string _encryptedAction = "Unchanged";
    [Reactive] private string _sparseFileAction = "Unchanged";
    [Reactive] private string _temporaryAction = "Unchanged";
    [Reactive] private string _offlineAction = "Unchanged";
    [Reactive] private string _notContentIndexedAction = "Unchanged";
    [Reactive] private string _createdTime = string.Empty;
    [Reactive] private string _accessedTime = string.Empty;
    [Reactive] private string _modifiedTime = string.Empty;
    [Reactive] private string _validationMessage = string.Empty;
    [Reactive] private bool _includeSubdirectories;

    public IReadOnlyList<string> AttributeActions { get; } = new[] {"Unchanged", "Set", "Clear"};

    public bool SupportsWindowsAttributes => OperatingSystem.IsWindows();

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

        if (!TryParseOptionalTime(CreatedTime, "creation", out var createdTime) ||
            !TryParseOptionalTime(AccessedTime, "access", out var accessedTime) ||
            !TryParseOptionalTime(ModifiedTime, "modified", out var modifiedTime))
        {
            return;
        }

        ValidationMessage = string.Empty;
        var report = new StringBuilder();
        var changedCount = 0;
        foreach (var selectedPath in _paths)
        {
            foreach (var path in GetPathsToChange(selectedPath, report).Reverse())
            {
                var changed = false;
                try
                {
                    var existing = File.GetAttributes(path);
                    var isDirectory = (existing & FileAttributes.Directory) != 0;
                    foreach (var (timestamp, kind) in new[]
                             {
                                 (modifiedTime, FileTimestamp.Modified),
                                 (createdTime, FileTimestamp.Created),
                                 (accessedTime, FileTimestamp.Accessed)
                             })
                    {
                        if (timestamp.HasValue && GetTimestamp(path, isDirectory, kind) != timestamp.Value)
                        {
                            SetTimestamp(path, isDirectory, kind, timestamp.Value);
                            changed = true;
                        }
                    }

                    const FileAttributes managed = FileAttributes.ReadOnly | FileAttributes.Hidden |
                                                   FileAttributes.System | FileAttributes.Archive |
                                                   FileAttributes.Compressed | FileAttributes.Encrypted |
                                                   FileAttributes.SparseFile | FileAttributes.Temporary |
                                                   FileAttributes.Offline | FileAttributes.NotContentIndexed;
                    var updated = existing & ~managed;
                    updated |= GetUpdatedAttribute(existing, FileAttributes.ReadOnly, ReadOnlyAction);
                    updated |= GetUpdatedAttribute(existing, FileAttributes.Hidden, HiddenAction);
                    updated |= GetUpdatedAttribute(existing, FileAttributes.System, SystemAction);
                    updated |= GetUpdatedAttribute(existing, FileAttributes.Archive, ArchiveAction);
                    updated |= GetUpdatedAttribute(existing, FileAttributes.Compressed, CompressedAction);
                    updated |= GetUpdatedAttribute(existing, FileAttributes.Encrypted, EncryptedAction);
                    updated |= GetUpdatedAttribute(existing, FileAttributes.SparseFile, SparseFileAction);
                    updated |= GetUpdatedAttribute(existing, FileAttributes.Temporary, TemporaryAction);
                    updated |= GetUpdatedAttribute(existing, FileAttributes.Offline, OfflineAction);
                    updated |= GetUpdatedAttribute(existing, FileAttributes.NotContentIndexed, NotContentIndexedAction);
                    if (updated == 0)
                    {
                        updated = FileAttributes.Normal;
                    }

                    if (updated != existing)
                    {
                        File.SetAttributes(path, updated);
                        changed = true;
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
                    if (changed)
                    {
                        changedCount++;
                    }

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

    private bool TryParseOptionalTime(string value, string timeName, out DateTime? timestamp)
    {
        timestamp = null;
        if (string.IsNullOrWhiteSpace(value))
        {
            return true;
        }

        if (!DateTime.TryParseExact(value.Trim(), "yyyy-MM-dd HH:mm:ss",
                System.Globalization.CultureInfo.InvariantCulture,
                System.Globalization.DateTimeStyles.AssumeLocal, out var parsed))
        {
            ValidationMessage = $"Enter the {timeName} time as yyyy-MM-dd HH:mm:ss, or leave it blank.";
            return false;
        }

        timestamp = parsed;
        return true;
    }

    private static DateTime GetTimestamp(string path, bool isDirectory, FileTimestamp kind) => (isDirectory, kind) switch
    {
        (true, FileTimestamp.Created) => Directory.GetCreationTime(path),
        (true, FileTimestamp.Accessed) => Directory.GetLastAccessTime(path),
        (true, FileTimestamp.Modified) => Directory.GetLastWriteTime(path),
        (false, FileTimestamp.Created) => File.GetCreationTime(path),
        (false, FileTimestamp.Accessed) => File.GetLastAccessTime(path),
        _ => File.GetLastWriteTime(path)
    };

    private static void SetTimestamp(string path, bool isDirectory, FileTimestamp kind, DateTime timestamp)
    {
        if (isDirectory)
        {
            switch (kind)
            {
                case FileTimestamp.Created:
                    Directory.SetCreationTime(path, timestamp);
                    break;
                case FileTimestamp.Accessed:
                    Directory.SetLastAccessTime(path, timestamp);
                    break;
                default:
                    Directory.SetLastWriteTime(path, timestamp);
                    break;
            }

            return;
        }

        switch (kind)
        {
            case FileTimestamp.Created:
                File.SetCreationTime(path, timestamp);
                break;
            case FileTimestamp.Accessed:
                File.SetLastAccessTime(path, timestamp);
                break;
            default:
                File.SetLastWriteTime(path, timestamp);
                break;
        }
    }

    private enum FileTimestamp
    {
        Created,
        Accessed,
        Modified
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
