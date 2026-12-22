using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace RikerCommander.Services.Abstractions.Models.MultiRename;

public enum MultiRenameCase
{
    Unchanged,
    Lower,
    Upper,
    TitleCase,
    FirstUpper
}

public enum MultiRenameSort
{
    Original,
    Name,
    Extension,
    ModifiedDate,
    Size
}

public sealed class MultiRenameRule
{
    public string NamePattern { get; set; } = "[N]";

    public string ExtensionPattern { get; set; } = "[E]";

    public string SearchFor { get; set; } = string.Empty;

    public string ReplaceWith { get; set; } = string.Empty;

    public bool UseRegex { get; set; }

    public bool CaseSensitive { get; set; }

    public MultiRenameCase Case { get; set; } = MultiRenameCase.Unchanged;

    public int CounterStart { get; set; } = 1;

    public int CounterStep { get; set; } = 1;

    public int CounterDigits { get; set; } = 1;

    public MultiRenameSort SortBy { get; set; } = MultiRenameSort.Original;

    public bool SortDescending { get; set; }
}

public sealed class MultiRenamePreset
{
    public string Name { get; set; }

    public MultiRenameRule Rule { get; set; }
}

public sealed class MultiRenameItem
{
    public string FullPath { get; set; }

    public string Name { get; set; }

    public bool IsDirectory { get; set; }

    public DateTime LastModifiedDateTime { get; set; }

    public long Size { get; set; }
}

public sealed class MultiRenamePreview : INotifyPropertyChanged
{
    private string _error;
    private bool _included = true;

    public MultiRenameItem Item { get; set; }

    public string OldName { get; set; }

    public string NewName { get; set; }

    public string Error
    {
        get => _error;
        set
        {
            if (_error == value)
            {
                return;
            }

            _error = value;
            OnPropertyChanged();
        }
    }

    /// <summary>
    /// An error produced while expanding the rule itself (for example an invalid
    /// regular expression). It is retained while a row is excluded so that
    /// re-including the row cannot silently discard the original validation error.
    /// </summary>
    public string IntrinsicError { get; set; }

    /// <summary>
    /// Controls whether this row participates in validation and execution.
    /// </summary>
    public bool Included
    {
        get => _included;
        set
        {
            if (_included == value)
            {
                return;
            }

            _included = value;
            OnPropertyChanged();
        }
    }

    public bool Changed => !string.Equals(OldName, NewName, StringComparison.Ordinal);

    public event PropertyChangedEventHandler PropertyChanged;

    private void OnPropertyChanged([CallerMemberName] string propertyName = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
}

public sealed class MultiRenameResult
{
    public MultiRenameResult(int renamed, IReadOnlyList<string> errors)
    {
        Renamed = renamed;
        Errors = errors;
    }

    public int Renamed { get; }

    public IReadOnlyList<string> Errors { get; }

    public bool Succeeded => Errors.Count == 0;
}
