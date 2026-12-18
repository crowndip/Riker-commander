using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Input;
using RikerCommander.ViewModels.Implementations.Dialogs.NavigationParameters;
using RikerCommander.ViewModels.Services;
using ReactiveUI.Reactive;

namespace RikerCommander.ViewModels.Implementations.Dialogs;

/// <summary>
/// Total Commander-style directory synchronization preview. The plan is always
/// visible and individually selectable before any copy or deletion is executed.
/// </summary>
public sealed class DirectorySynchronizationDialogViewModel :
    ParameterizedDialogViewModelBaseAsync<DialogResultBase, DirectorySynchronizationNavigationParameter>
{
    private string _leftDirectory = string.Empty;
    private string _rightDirectory = string.Empty;
    private DirectorySynchronizationMode _selectedMode = DirectorySynchronizationMode.Preview;
    private string _includeMasks = "*";
    private string _excludeMasks = string.Empty;
    private double _timestampToleranceSeconds = 2;
    private bool _propagateDeletions;
    private bool _compareFileContents;
    private bool _isBusy;
    private string _statusMessage = string.Empty;

    public IReadOnlyList<DirectorySynchronizationMode> Modes { get; } =
        Enum.GetValues<DirectorySynchronizationMode>();

    public ObservableCollection<DirectorySynchronizationItem> Items { get; } = new();

    public string LeftDirectory
    {
        get => _leftDirectory;
        private set => this.RaiseAndSetIfChanged(ref _leftDirectory, value);
    }

    public string RightDirectory
    {
        get => _rightDirectory;
        private set => this.RaiseAndSetIfChanged(ref _rightDirectory, value);
    }

    public DirectorySynchronizationMode SelectedMode
    {
        get => _selectedMode;
        set => this.RaiseAndSetIfChanged(ref _selectedMode, value);
    }

    public string IncludeMasks
    {
        get => _includeMasks;
        set => this.RaiseAndSetIfChanged(ref _includeMasks, value);
    }

    public string ExcludeMasks
    {
        get => _excludeMasks;
        set => this.RaiseAndSetIfChanged(ref _excludeMasks, value);
    }

    public double TimestampToleranceSeconds
    {
        get => _timestampToleranceSeconds;
        set => this.RaiseAndSetIfChanged(ref _timestampToleranceSeconds, value);
    }

    public bool PropagateDeletions
    {
        get => _propagateDeletions;
        set => this.RaiseAndSetIfChanged(ref _propagateDeletions, value);
    }

    public bool CompareFileContents
    {
        get => _compareFileContents;
        set => this.RaiseAndSetIfChanged(ref _compareFileContents, value);
    }

    public bool IsBusy
    {
        get => _isBusy;
        private set => this.RaiseAndSetIfChanged(ref _isBusy, value);
    }

    public string StatusMessage
    {
        get => _statusMessage;
        private set => this.RaiseAndSetIfChanged(ref _statusMessage, value);
    }

    public ICommand CompareCommand { get; }

    public ICommand SynchronizeCommand { get; }

    public ICommand SelectAllCommand { get; }

    public ICommand SelectNoneCommand { get; }

    public DirectorySynchronizationDialogViewModel()
    {
        CompareCommand = ReactiveCommand.CreateFromTask(CompareAsync);
        SynchronizeCommand = ReactiveCommand.CreateFromTask(SynchronizeAsync);
        SelectAllCommand = ReactiveCommand.Create(() => SetSelection(true));
        SelectNoneCommand = ReactiveCommand.Create(() => SetSelection(false));
    }

    public override async Task ActivateAsync(
        DirectorySynchronizationNavigationParameter parameter,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(parameter);
        LeftDirectory = Path.GetFullPath(parameter.LeftDirectory);
        RightDirectory = Path.GetFullPath(parameter.RightDirectory);
        EnsureIndependentRoots(LeftDirectory, RightDirectory);
        await CompareAsync();
    }

    private async Task CompareAsync()
    {
        IsBusy = true;
        StatusMessage = "Comparing directories…";
        try
        {
            var plan = await Task.Run(() => DirectorySynchronizationPlanner.Build(
                LeftDirectory,
                RightDirectory,
                SelectedMode,
                IncludeMasks,
                ExcludeMasks,
                TimestampToleranceSeconds,
                PropagateDeletions,
                CompareFileContents));
            Items.Clear();
            foreach (var item in plan)
            {
                Items.Add(item);
            }

            var actionable = Items.Count(item => item.IsActionable);
            var conflicts = Items.Count(item => item.Action == DirectorySynchronizationAction.Conflict);
            StatusMessage = $"Compared {Items.Count:N0} file(s): {actionable:N0} action(s), {conflicts:N0} conflict(s). " +
                            (PropagateDeletions ? "Deletion propagation is enabled." : "No files will be deleted.") +
                            (CompareFileContents ? " Content hashes were checked." : string.Empty);
        }
        catch (Exception exception)
        {
            Items.Clear();
            StatusMessage = $"Comparison failed: {exception.Message}";
        }
        finally
        {
            IsBusy = false;
        }
    }

    private async Task SynchronizeAsync()
    {
        var selected = Items.Where(item => item.IsSelected && item.IsActionable).ToArray();
        if (selected.Length == 0)
        {
            StatusMessage = "No synchronization actions are selected.";
            return;
        }

        IsBusy = true;
        var completed = 0;
        try
        {
            foreach (var item in selected)
            {
                try
                {
                    await Task.Run(() => Execute(item));
                    item.Result = "Completed";
                    item.IsSelected = false;
                    completed++;
                }
                catch (Exception exception)
                {
                    item.Result = $"Error: {exception.Message}";
                }
            }

            StatusMessage = $"Completed {completed:N0} of {selected.Length:N0} selected action(s). " +
                            "Run Compare again to refresh the plan.";
        }
        finally
        {
            IsBusy = false;
        }
    }

    private void Execute(DirectorySynchronizationItem item)
    {
        var left = SafeCombine(LeftDirectory, item.RelativePath);
        var right = SafeCombine(RightDirectory, item.RelativePath);
        switch (item.Action)
        {
            case DirectorySynchronizationAction.CopyLeftToRight:
                CopyFileTransactional(left, right);
                break;
            case DirectorySynchronizationAction.CopyRightToLeft:
                CopyFileTransactional(right, left);
                break;
            case DirectorySynchronizationAction.DeleteLeft:
                DeleteFileTransactional(left);
                break;
            case DirectorySynchronizationAction.DeleteRight:
                DeleteFileTransactional(right);
                break;
            default:
                throw new InvalidOperationException("The selected row has no executable synchronization action.");
        }
    }

    private void SetSelection(bool selected)
    {
        foreach (var item in Items)
        {
            item.IsSelected = selected;
        }
    }

    private static void CopyFileTransactional(string source, string target)
    {
        if (!File.Exists(source))
        {
            throw new FileNotFoundException("The synchronization source disappeared.", source);
        }

        var targetDirectory = Path.GetDirectoryName(target) ??
                              throw new InvalidOperationException("The target directory is unavailable.");
        Directory.CreateDirectory(targetDirectory);
        var temporary = Path.Combine(targetDirectory,
            $".{Path.GetFileName(target)}.rikercommander-sync-{Guid.NewGuid():N}.tmp");
        try
        {
            File.Copy(source, temporary, false);
            if (new FileInfo(source).Length != new FileInfo(temporary).Length)
            {
                throw new IOException("The staged copy length does not match the source.");
            }
            File.SetLastWriteTimeUtc(temporary, File.GetLastWriteTimeUtc(source));
            File.Move(temporary, target, true);
        }
        finally
        {
            if (File.Exists(temporary))
            {
                File.Delete(temporary);
            }
        }
    }

    private static void DeleteFileTransactional(string path)
    {
        if (!File.Exists(path))
        {
            throw new FileNotFoundException("The file selected for deletion disappeared.", path);
        }

        var directory = Path.GetDirectoryName(path) ??
                        throw new InvalidOperationException("The file directory is unavailable.");
        var staged = Path.Combine(directory, $".{Path.GetFileName(path)}.rikercommander-delete-{Guid.NewGuid():N}.tmp");
        File.Move(path, staged);
        try
        {
            File.Delete(staged);
        }
        catch
        {
            if (File.Exists(staged) && !File.Exists(path))
            {
                File.Move(staged, path);
            }
            throw;
        }
    }

    private static string SafeCombine(string root, string relativePath)
    {
        var fullRoot = Path.GetFullPath(root).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        var combined = Path.GetFullPath(Path.Combine(fullRoot, relativePath));
        if (!combined.StartsWith(fullRoot + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
        {
            throw new IOException($"The synchronization path escapes its root: {relativePath}");
        }
        return combined;
    }

    private static void EnsureIndependentRoots(string left, string right)
    {
        var leftRoot = left.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        var rightRoot = right.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        if (string.Equals(leftRoot, rightRoot, StringComparison.OrdinalIgnoreCase) ||
            leftRoot.StartsWith(rightRoot + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase) ||
            rightRoot.StartsWith(leftRoot + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException("Synchronization roots must be different and must not contain one another.");
        }
    }
}
