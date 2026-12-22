using System;
using System.IO;
using ReactiveUI.Reactive;

namespace RikerCommander.ViewModels.Implementations.Dialogs;

/// <summary>
/// One file within a duplicate group, flattened for display in a single grid.
/// <see cref="IsFirstInGroup"/> marks the entry the planner would keep by
/// default (oldest by last-write time) so "Select all but first" stays safe.
/// </summary>
public sealed class DuplicateFinderRow : ViewModelBase
{
    private bool _isSelected;

    public int GroupNumber { get; }

    public string FullPath { get; }

    public string FileName => Path.GetFileName(FullPath);

    public string DirectoryPath => Path.GetDirectoryName(FullPath) ?? string.Empty;

    public long SizeBytes { get; }

    public DateTime LastModifiedUtc { get; }

    public string Hash { get; }

    public bool IsFirstInGroup { get; }

    public bool IsSelected
    {
        get => _isSelected;
        set => this.RaiseAndSetIfChanged(ref _isSelected, value);
    }

    public DuplicateFinderRow(
        int groupNumber,
        string fullPath,
        long sizeBytes,
        DateTime lastModifiedUtc,
        string hash,
        bool isFirstInGroup)
    {
        GroupNumber = groupNumber;
        FullPath = fullPath;
        SizeBytes = sizeBytes;
        LastModifiedUtc = lastModifiedUtc;
        Hash = hash;
        IsFirstInGroup = isFirstInGroup;
        _isSelected = !isFirstInGroup;
    }
}
