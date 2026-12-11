using System;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Windows.Input;
using RikerCommander.ViewModels.Services.Interfaces;
using ReactiveUI.Reactive;

namespace RikerCommander.ViewModels.Implementations.MainWindow;

/// <summary>
/// A lazily populated directory node used by the persistent separate-tree pane.
/// Only the expanded branch is enumerated, and reparse points are not followed.
/// </summary>
public sealed class DirectoryTreeNodeViewModel : ViewModelBase
{
    // IgnoreInaccessible avoids first-chance UnauthorizedAccessException for protected directories.
    private static readonly EnumerationOptions NavigableDirectoriesOptions = new()
    {
        IgnoreInaccessible = true,
        AttributesToSkip = FileAttributes.ReparsePoint,
        RecurseSubdirectories = false
    };

    private readonly IFilesOperationsMediator _filesOperationsMediator;
    private readonly bool _isPlaceholder;
    private bool _childrenLoaded;
    private bool _isExpanded;

    public string Name { get; }

    public string FullPath { get; }

    public ObservableCollection<DirectoryTreeNodeViewModel> Children { get; }

    public bool IsExpanded
    {
        get => _isExpanded;
        set
        {
            if (this.RaiseAndSetIfChanged(ref _isExpanded, value) && value)
            {
                LoadChildren();
            }
        }
    }

    public ICommand OpenCommand { get; }

    public DirectoryTreeNodeViewModel(string path, IFilesOperationsMediator filesOperationsMediator)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            throw new ArgumentException("A directory path is required.", nameof(path));
        }

        FullPath = Path.GetFullPath(path);
        _filesOperationsMediator = filesOperationsMediator ??
                                   throw new ArgumentNullException(nameof(filesOperationsMediator));
        Name = GetDisplayName(FullPath);
        Children = new ObservableCollection<DirectoryTreeNodeViewModel>();
        OpenCommand = ReactiveCommand.Create(Open);

        if (HasChildDirectories(FullPath))
        {
            Children.Add(CreatePlaceholder());
        }
    }

    private DirectoryTreeNodeViewModel()
    {
        _isPlaceholder = true;
        Name = "Loading…";
        FullPath = string.Empty;
        Children = new ObservableCollection<DirectoryTreeNodeViewModel>();
    }

    private static DirectoryTreeNodeViewModel CreatePlaceholder() => new();

    public void ExpandTo(string directory)
    {
        if (_isPlaceholder || string.IsNullOrWhiteSpace(directory))
        {
            return;
        }

        var target = Path.GetFullPath(directory);
        var comparison = OperatingSystem.IsWindows()
            ? StringComparison.OrdinalIgnoreCase
            : StringComparison.Ordinal;
        if (!IsSameOrDescendant(target, FullPath, comparison))
        {
            return;
        }

        IsExpanded = true;
        var child = Children.FirstOrDefault(candidate =>
            !candidate._isPlaceholder &&
            IsSameOrDescendant(target, candidate.FullPath, comparison));
        child?.ExpandTo(target);
    }

    private static bool IsSameOrDescendant(string target, string candidate, StringComparison comparison)
    {
        if (string.Equals(target, candidate, comparison))
        {
            return true;
        }

        var prefix = Path.EndsInDirectorySeparator(candidate)
            ? candidate
            : candidate + Path.DirectorySeparatorChar;
        return target.StartsWith(prefix, comparison);
    }

    private void Open()
    {
        if (!_isPlaceholder && Directory.Exists(FullPath) &&
            _filesOperationsMediator.ActiveFilesPanelViewModel is not null)
        {
            _filesOperationsMediator.ActiveFilesPanelViewModel.CurrentDirectory = FullPath;
        }
    }

    private void LoadChildren()
    {
        if (_isPlaceholder || _childrenLoaded)
        {
            return;
        }

        _childrenLoaded = true;
        Children.Clear();
        try
        {
            foreach (var directory in Directory.EnumerateDirectories(FullPath, "*", NavigableDirectoriesOptions)
                         .OrderBy(GetDisplayName, StringComparer.OrdinalIgnoreCase))
            {
                Children.Add(new DirectoryTreeNodeViewModel(directory, _filesOperationsMediator));
            }
        }
        catch (Exception)
        {
            // Access can disappear while expanding a network or removable directory.
            // Keeping the node empty is preferable to breaking the complete tree pane.
        }
    }

    private static bool HasChildDirectories(string path)
    {
        try
        {
            return Directory.EnumerateDirectories(path, "*", NavigableDirectoriesOptions).Any();
        }
        catch (Exception)
        {
            return false;
        }
    }

    private static string GetDisplayName(string path)
    {
        var trimmed = Path.TrimEndingDirectorySeparator(path);
        var name = Path.GetFileName(trimmed);
        return string.IsNullOrEmpty(name) ? path : name;
    }
}
