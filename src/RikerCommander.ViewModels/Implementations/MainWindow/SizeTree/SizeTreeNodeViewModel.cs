using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Globalization;
using System.Linq;
using System.Runtime.CompilerServices;
using Avalonia.Media;

namespace RikerCommander.ViewModels.Implementations.MainWindow.SizeTree;

/// <summary>
/// One folder (or the "[N files]" summary of a folder's own files) in the Size Tree.
/// A lightweight INotifyPropertyChanged implementation is used because a full drive can contain
/// hundreds of thousands of folders.
/// </summary>
public sealed class SizeTreeNodeViewModel : INotifyPropertyChanged
{
    private static readonly IBrush LargeBrush = new SolidColorBrush(Color.FromRgb(0xD9, 0x4F, 0x3D));
    private static readonly IBrush MediumBrush = new SolidColorBrush(Color.FromRgb(0xE8, 0x9A, 0x2C));
    private static readonly IBrush SmallBrush = new SolidColorBrush(Color.FromRgb(0x3E, 0x9A, 0x55));
    private static readonly IBrush FilesBrush = new SolidColorBrush(Color.FromRgb(0x6B, 0x8E, 0xC6));

    private long _size;
    private long _fileCount;
    private long _folderCount;
    private double _percent = 100;
    private bool _isExpanded;
    private bool _isAccessDenied;

    public SizeTreeNodeViewModel(string name, string fullPath, bool isFilesEntry = false)
    {
        Name = name;
        FullPath = fullPath;
        IsFilesEntry = isFilesEntry;
    }

    public event PropertyChangedEventHandler PropertyChanged;

    public string Name { get; private set; }

    /// <summary>The folder path. For a files entry this is the folder that contains the files.</summary>
    public string FullPath { get; }

    public bool IsFilesEntry { get; }

    public SizeTreeNodeViewModel Parent { get; internal set; }

    public ObservableCollection<SizeTreeNodeViewModel> Children { get; } = new();

    public long Size
    {
        get => _size;
        internal set
        {
            if (Set(ref _size, value))
            {
                OnPropertyChanged(nameof(SizeText));
                OnPropertyChanged(nameof(ToolTipText));
            }
        }
    }

    /// <summary>Number of files in this folder and all its subfolders.</summary>
    public long FileCount
    {
        get => _fileCount;
        internal set
        {
            if (Set(ref _fileCount, value))
            {
                OnPropertyChanged(nameof(DetailsText));
                OnPropertyChanged(nameof(ToolTipText));
            }
        }
    }

    /// <summary>Number of subfolders (recursive).</summary>
    public long FolderCount
    {
        get => _folderCount;
        internal set
        {
            if (Set(ref _folderCount, value))
            {
                OnPropertyChanged(nameof(DetailsText));
                OnPropertyChanged(nameof(ToolTipText));
            }
        }
    }

    /// <summary>Share of the parent's size in percent (0-100).</summary>
    public double Percent
    {
        get => _percent;
        internal set
        {
            if (Set(ref _percent, value))
            {
                OnPropertyChanged(nameof(PercentText));
                OnPropertyChanged(nameof(BarBrush));
                OnPropertyChanged(nameof(ToolTipText));
            }
        }
    }

    public bool IsExpanded
    {
        get => _isExpanded;
        set => Set(ref _isExpanded, value);
    }

    public bool IsAccessDenied
    {
        get => _isAccessDenied;
        internal set
        {
            if (Set(ref _isAccessDenied, value))
            {
                OnPropertyChanged(nameof(DetailsText));
            }
        }
    }

    public string SizeText => FormatSize(Size);

    public string PercentText => Percent.ToString("0.0", CultureInfo.CurrentCulture) + " %";

    public string DetailsText
    {
        get
        {
            if (IsAccessDenied)
            {
                return "no access";
            }

            if (IsFilesEntry)
            {
                return string.Empty;
            }

            return FolderCount > 0
                ? $"{FileCount:N0} files, {FolderCount:N0} folders"
                : $"{FileCount:N0} files";
        }
    }

    public string ToolTipText => $"{FullPath}\n{SizeText} ({Size:N0} bytes) - {PercentText} of parent\n{DetailsText}";

    public IBrush BarBrush => IsFilesEntry
        ? FilesBrush
        : Percent >= 50 ? LargeBrush : Percent >= 20 ? MediumBrush : SmallBrush;

    public IEnumerable<SizeTreeNodeViewModel> Ancestors()
    {
        for (var node = Parent; node is not null; node = node.Parent)
        {
            yield return node;
        }
    }

    /// <summary>Replaces this node's content with a freshly scanned node of the same folder.</summary>
    internal void ReplaceContentWith(SizeTreeNodeViewModel scanned)
    {
        var expandedPaths = new HashSet<string>(
            Descendants().Where(node => node.IsExpanded && !node.IsFilesEntry).Select(node => node.FullPath),
            StringComparer.OrdinalIgnoreCase);

        Children.Clear();
        foreach (var child in scanned.Children.ToArray())
        {
            child.Parent = this;
            Children.Add(child);
            foreach (var node in child.DescendantsAndSelf().Where(node => expandedPaths.Contains(node.FullPath) && !node.IsFilesEntry))
            {
                node.IsExpanded = true;
            }
        }

        Size = scanned.Size;
        FileCount = scanned.FileCount;
        FolderCount = scanned.FolderCount;
        IsAccessDenied = scanned.IsAccessDenied;
    }

    internal void RenameFilesEntry(long fileCount) =>
        SetName(fileCount == 1 ? "[1 file]" : $"[{fileCount:N0} files]");

    internal void SetName(string name)
    {
        if (Name != name)
        {
            Name = name;
            OnPropertyChanged(nameof(Name));
        }
    }

    internal void UpdatePercentOfChildren()
    {
        foreach (var child in Children)
        {
            child.Percent = Size > 0 ? Math.Round(child.Size * 100.0 / Size, 1) : 0;
        }
    }

    internal void SortChildren()
    {
        var sorted = Children.OrderByDescending(child => child.Size).ThenBy(child => child.IsFilesEntry)
            .ThenBy(child => child.Name, StringComparer.CurrentCultureIgnoreCase).ToArray();
        for (var index = 0; index < sorted.Length; index++)
        {
            var current = Children.IndexOf(sorted[index]);
            if (current != index)
            {
                Children.Move(current, index);
            }
        }
    }

    internal IEnumerable<SizeTreeNodeViewModel> DescendantsAndSelf()
    {
        var stack = new Stack<SizeTreeNodeViewModel>();
        stack.Push(this);
        while (stack.Count > 0)
        {
            var node = stack.Pop();
            yield return node;
            foreach (var child in node.Children)
            {
                stack.Push(child);
            }
        }
    }

    private IEnumerable<SizeTreeNodeViewModel> Descendants() => DescendantsAndSelf().Skip(1);

    public static string FormatSize(long bytes)
    {
        string[] units = ["B", "KB", "MB", "GB", "TB", "PB"];
        double value = bytes;
        var unit = 0;
        while (value >= 1024 && unit < units.Length - 1)
        {
            value /= 1024;
            unit++;
        }

        var format = unit == 0 ? "0" : value >= 100 ? "0" : value >= 10 ? "0.0" : "0.00";
        return value.ToString(format, CultureInfo.CurrentCulture) + " " + units[unit];
    }

    public override string ToString() => $"{Name} ({SizeText})";

    private bool Set<T>(ref T field, T value, [CallerMemberName] string propertyName = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value))
        {
            return false;
        }

        field = value;
        OnPropertyChanged(propertyName);
        return true;
    }

    private void OnPropertyChanged(string propertyName) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
}
