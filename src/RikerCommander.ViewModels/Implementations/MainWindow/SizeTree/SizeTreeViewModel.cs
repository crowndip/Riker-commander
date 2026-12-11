using System;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Input;
using RikerCommander.Extensions;
using RikerCommander.ViewModels.Interfaces.MainWindow.FilePanels;
using RikerCommander.ViewModels.Services.Interfaces;
using ReactiveUI.Reactive;

namespace RikerCommander.ViewModels.Implementations.MainWindow.SizeTree;

/// <summary>
/// TreeSize-like view that measures a whole drive (or folder) and shows folders sorted by size.
/// It replaces the inactive pane; selecting a folder shows its content in the active pane.
/// </summary>
public sealed class SizeTreeViewModel : ViewModelBase, IDisposable
{
    private const double FollowLargestThreshold = 25;

    private readonly IFilesOperationsMediator _filesOperationsMediator;
    private CancellationTokenSource _cancellation;
    private SizeTreeNodeViewModel _selectedNode;
    private string _rootPath = string.Empty;
    private string _statusText = string.Empty;
    private string _driveText = string.Empty;
    private bool _isVisible;
    private bool _isScanning;
    private bool _suppressNavigation;

    public SizeTreeViewModel(IFilesOperationsMediator filesOperationsMediator)
    {
        _filesOperationsMediator = filesOperationsMediator ??
                                   throw new ArgumentNullException(nameof(filesOperationsMediator));

        ScanCommand = ReactiveCommand.CreateFromTask(() => ScanAsync(RootPath));
        ScanDriveCommand = ReactiveCommand.CreateFromTask(() => ScanAsync(GetActiveDriveRoot()));
        ScanCurrentFolderCommand = ReactiveCommand.CreateFromTask(
            () => ScanAsync(_filesOperationsMediator.ActiveFilesPanelViewModel?.CurrentDirectory));
        ScanFromSelectedCommand = ReactiveCommand.CreateFromTask(
            () => SelectedNode is null ? Task.CompletedTask : ScanAsync(SelectedNode.FullPath));
        RescanSelectedCommand = ReactiveCommand.CreateFromTask(RescanSelectedAsync);
        StopCommand = ReactiveCommand.Create(Stop);
        CloseCommand = ReactiveCommand.Create(Close);
        FollowLargestCommand = ReactiveCommand.Create(FollowLargest);
        CollapseAllCommand = ReactiveCommand.Create(CollapseAll);
        SelectParentCommand = ReactiveCommand.Create(SelectParent);

        _filesOperationsMediator.SizeTreeChanged += OnSizeTreeChanged;
    }

    public ObservableCollection<SizeTreeNodeViewModel> Roots { get; } = new();

    public ICommand ScanCommand { get; }

    public ICommand ScanDriveCommand { get; }

    public ICommand ScanCurrentFolderCommand { get; }

    public ICommand ScanFromSelectedCommand { get; }

    public ICommand RescanSelectedCommand { get; }

    public ICommand StopCommand { get; }

    public ICommand CloseCommand { get; }

    public ICommand FollowLargestCommand { get; }

    public ICommand CollapseAllCommand { get; }

    public ICommand SelectParentCommand { get; }

    /// <summary>Raised after a programmatic selection so the view can bring the node into view.</summary>
    public event EventHandler<SizeTreeNodeViewModel> NodeRevealRequested;

    public bool IsVisible
    {
        get => _isVisible;
        private set => this.RaiseAndSetIfChanged(ref _isVisible, value);
    }

    public bool IsScanning
    {
        get => _isScanning;
        private set
        {
            this.RaiseAndSetIfChanged(ref _isScanning, value);
            this.RaisePropertyChanged(nameof(IsIdle));
        }
    }

    public bool IsIdle => !IsScanning;

    public string RootPath
    {
        get => _rootPath;
        set => this.RaiseAndSetIfChanged(ref _rootPath, value ?? string.Empty);
    }

    public string StatusText
    {
        get => _statusText;
        private set => this.RaiseAndSetIfChanged(ref _statusText, value);
    }

    public string DriveText
    {
        get => _driveText;
        private set => this.RaiseAndSetIfChanged(ref _driveText, value);
    }

    public SizeTreeNodeViewModel Root => Roots.FirstOrDefault();

    public SizeTreeNodeViewModel SelectedNode
    {
        get => _selectedNode;
        set
        {
            if (ReferenceEquals(_selectedNode, value))
            {
                return;
            }

            this.RaiseAndSetIfChanged(ref _selectedNode, value);
            if (!_suppressNavigation)
            {
                ShowInActivePane(value);
            }
        }
    }

    /// <summary>Shows the folder of <paramref name="node"/> in the active (opposite) pane.</summary>
    public void ShowInActivePane(SizeTreeNodeViewModel node)
    {
        var panel = _filesOperationsMediator.ActiveFilesPanelViewModel;
        if (node is null || panel is null || !Directory.Exists(node.FullPath))
        {
            return;
        }

        if (!string.Equals(Path.TrimEndingDirectorySeparator(panel.CurrentDirectory ?? string.Empty),
                Path.TrimEndingDirectorySeparator(node.FullPath), StringComparison.OrdinalIgnoreCase))
        {
            panel.CurrentDirectory = node.FullPath;
        }
    }

    public async Task ScanAsync(string path)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            StatusText = "Choose a drive or folder to scan.";
            return;
        }

        string fullPath;
        try
        {
            fullPath = Path.GetFullPath(path.Trim());
        }
        catch (Exception exception) when (exception is ArgumentException or NotSupportedException or PathTooLongException)
        {
            StatusText = $"Invalid path: {path}";
            return;
        }

        if (!Directory.Exists(fullPath))
        {
            StatusText = $"Folder not found: {fullPath}";
            return;
        }

        var cancellation = BeginScan();
        RootPath = fullPath;
        UpdateDriveText(fullPath);
        StatusText = $"Scanning {fullPath}…";
        var stopwatch = Stopwatch.StartNew();
        var progress = new Progress<SizeScanProgress>(update =>
        {
            if (!cancellation.IsCancellationRequested)
            {
                StatusText = $"Scanning… {SizeTreeNodeViewModel.FormatSize(update.Bytes)} in {update.Files:N0} files, " +
                             $"{update.Folders:N0} folders ({FormatElapsed(stopwatch.Elapsed)}) – {update.CurrentPath}";
            }
        });

        long inaccessible = 0;
        var countingProgress = new CountingProgress(progress, value => Interlocked.Exchange(ref inaccessible, value));
        try
        {
            var root = await DirectorySizeScanner.ScanAsync(fullPath, countingProgress, cancellation.Token);
            if (cancellation.IsCancellationRequested)
            {
                return;
            }

            _suppressNavigation = true;
            try
            {
                Roots.Clear();
                root.IsExpanded = true;
                Roots.Add(root);
                SelectedNode = null;
            }
            finally
            {
                _suppressNavigation = false;
            }

            this.RaisePropertyChanged(nameof(Root));
            StatusText = BuildSummary(root, stopwatch.Elapsed, Interlocked.Read(ref inaccessible));
        }
        catch (OperationCanceledException)
        {
            StatusText = Roots.Count > 0
                ? "Scan stopped. Showing the previous result."
                : "Scan stopped.";
        }
        finally
        {
            EndScan(cancellation);
        }
    }

    public async Task RescanSelectedAsync()
    {
        var node = SelectedNode;
        if (node is null || IsScanning)
        {
            return;
        }

        if (node.IsFilesEntry)
        {
            node = node.Parent ?? node;
        }

        if (node.Parent is null)
        {
            await ScanAsync(node.FullPath);
            return;
        }

        var cancellation = BeginScan();
        var stopwatch = Stopwatch.StartNew();
        StatusText = $"Rescanning {node.FullPath}…";
        try
        {
            if (!Directory.Exists(node.FullPath))
            {
                RemoveNode(node);
                StatusText = $"{node.FullPath} no longer exists and was removed from the tree.";
                return;
            }

            var scanned = await DirectorySizeScanner.ScanAsync(node.FullPath, null, cancellation.Token);
            if (cancellation.IsCancellationRequested)
            {
                return;
            }

            var sizeDelta = scanned.Size - node.Size;
            var fileDelta = scanned.FileCount - node.FileCount;
            var folderDelta = scanned.FolderCount - node.FolderCount;
            node.ReplaceContentWith(scanned);
            ApplyDeltaToAncestors(node, sizeDelta, fileDelta, folderDelta);
            StatusText = $"Rescanned {node.FullPath}: {node.SizeText} " +
                         $"({FormatDelta(sizeDelta)}) in {FormatElapsed(stopwatch.Elapsed)}.";
        }
        catch (OperationCanceledException)
        {
            StatusText = "Rescan stopped.";
        }
        finally
        {
            EndScan(cancellation);
        }
    }

    public void FollowLargest()
    {
        var node = SelectedNode ?? Root;
        if (node is null)
        {
            return;
        }

        if (node.IsFilesEntry)
        {
            node = node.Parent ?? node;
        }

        for (var depth = 0; depth < 64; depth++)
        {
            var largest = node.Children.Where(child => !child.IsFilesEntry).MaxBy(child => child.Size);
            if (largest is null || largest.Percent < FollowLargestThreshold)
            {
                break;
            }

            node.IsExpanded = true;
            node = largest;
        }

        SelectAndReveal(node);
    }

    public void SelectAndReveal(SizeTreeNodeViewModel node)
    {
        if (node is null)
        {
            return;
        }

        foreach (var ancestor in node.Ancestors())
        {
            ancestor.IsExpanded = true;
        }

        SelectedNode = node;
        NodeRevealRequested?.Invoke(this, node);
    }

    public void Dispose()
    {
        _filesOperationsMediator.SizeTreeChanged -= OnSizeTreeChanged;
        _cancellation?.Cancel();
        _cancellation?.Dispose();
        _cancellation = null;
    }

    private void OnSizeTreeChanged(object sender, EventArgs eventArgs)
    {
        IsVisible = _filesOperationsMediator.IsSizeTreeEnabled;
        if (!IsVisible)
        {
            Stop();
            return;
        }

        var driveRoot = GetActiveDriveRoot();
        var hasSameRoot = Root is not null && driveRoot is not null &&
                          Root.FullPath.StartsWith(driveRoot, StringComparison.OrdinalIgnoreCase);
        if (!IsScanning && !hasSameRoot)
        {
            ScanAsync(driveRoot).Forget();
        }
    }

    private string GetActiveDriveRoot()
    {
        var directory = _filesOperationsMediator.ActiveFilesPanelViewModel?.CurrentDirectory;
        if (string.IsNullOrWhiteSpace(directory))
        {
            return null;
        }

        try
        {
            var root = Path.GetPathRoot(Path.GetFullPath(directory));
            return string.IsNullOrEmpty(root) ? directory : root;
        }
        catch (Exception exception) when (exception is ArgumentException or NotSupportedException or PathTooLongException)
        {
            return null;
        }
    }

    private void Stop() => _cancellation?.Cancel();

    private void Close()
    {
        if (_filesOperationsMediator.IsSizeTreeEnabled)
        {
            _filesOperationsMediator.ToggleSizeTree();
        }
    }

    private void CollapseAll()
    {
        if (Root is null)
        {
            return;
        }

        foreach (var node in Root.DescendantsAndSelf().Skip(1))
        {
            node.IsExpanded = false;
        }

        Root.IsExpanded = true;
        SelectAndReveal(Root);
    }

    private void SelectParent()
    {
        if (SelectedNode?.Parent is { } parent)
        {
            SelectAndReveal(parent);
        }
    }

    private CancellationTokenSource BeginScan()
    {
        _cancellation?.Cancel();
        _cancellation?.Dispose();
        _cancellation = new CancellationTokenSource();
        IsScanning = true;
        return _cancellation;
    }

    private void EndScan(CancellationTokenSource cancellation)
    {
        if (ReferenceEquals(_cancellation, cancellation))
        {
            IsScanning = false;
        }
    }

    private void RemoveNode(SizeTreeNodeViewModel node)
    {
        var parent = node.Parent;
        if (parent is null)
        {
            return;
        }

        if (ReferenceEquals(SelectedNode, node))
        {
            _suppressNavigation = true;
            SelectedNode = parent;
            _suppressNavigation = false;
        }

        parent.Children.Remove(node);
        ApplyDeltaToAncestors(node, -node.Size, -node.FileCount, -(node.FolderCount + 1), parent);
    }

    private static void ApplyDeltaToAncestors(SizeTreeNodeViewModel node, long sizeDelta, long fileDelta,
        long folderDelta, SizeTreeNodeViewModel firstAncestor = null)
    {
        var parent = firstAncestor ?? node.Parent;
        for (var ancestor = parent; ancestor is not null; ancestor = ancestor.Parent)
        {
            ancestor.Size += sizeDelta;
            ancestor.FileCount += fileDelta;
            ancestor.FolderCount += folderDelta;
        }

        for (var ancestor = parent; ancestor is not null; ancestor = ancestor.Parent)
        {
            ancestor.SortChildren();
            ancestor.UpdatePercentOfChildren();
        }
    }

    private void UpdateDriveText(string path)
    {
        try
        {
            var root = Path.GetPathRoot(path);
            if (string.IsNullOrEmpty(root))
            {
                DriveText = string.Empty;
                return;
            }

            var drive = new DriveInfo(root);
            if (!drive.IsReady)
            {
                DriveText = string.Empty;
                return;
            }

            var used = drive.TotalSize - drive.TotalFreeSpace;
            var usedPercent = drive.TotalSize > 0 ? used * 100.0 / drive.TotalSize : 0;
            var label = string.IsNullOrWhiteSpace(drive.VolumeLabel) ? drive.Name : $"{drive.Name} ({drive.VolumeLabel})";
            DriveText = $"{label}: {SizeTreeNodeViewModel.FormatSize(used)} used of " +
                        $"{SizeTreeNodeViewModel.FormatSize(drive.TotalSize)} " +
                        $"({usedPercent.ToString("0", CultureInfo.CurrentCulture)} %), " +
                        $"{SizeTreeNodeViewModel.FormatSize(drive.TotalFreeSpace)} free";
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ArgumentException)
        {
            DriveText = string.Empty;
        }
    }

    private static string BuildSummary(SizeTreeNodeViewModel root, TimeSpan elapsed, long inaccessible)
    {
        var summary = $"{root.SizeText} in {root.FileCount:N0} files and {root.FolderCount:N0} folders, " +
                      $"scanned in {FormatElapsed(elapsed)}.";
        if (inaccessible > 0)
        {
            summary += $" {inaccessible:N0} folders skipped (no access).";
        }

        return summary + " Click a folder to show it in the other pane.";
    }

    private static string FormatDelta(long delta) => delta switch
    {
        0 => "unchanged",
        > 0 => "+" + SizeTreeNodeViewModel.FormatSize(delta),
        _ => "−" + SizeTreeNodeViewModel.FormatSize(-delta)
    };

    private static string FormatElapsed(TimeSpan elapsed) => elapsed.TotalMinutes >= 1
        ? $"{(int)elapsed.TotalMinutes}m {elapsed.Seconds:00}s"
        : $"{elapsed.TotalSeconds.ToString("0.0", CultureInfo.CurrentCulture)}s";

    private sealed class CountingProgress(IProgress<SizeScanProgress> inner, Action<long> onInaccessible)
        : IProgress<SizeScanProgress>
    {
        public void Report(SizeScanProgress value)
        {
            onInaccessible(value.InaccessibleFolders);
            inner.Report(value);
        }
    }
}
