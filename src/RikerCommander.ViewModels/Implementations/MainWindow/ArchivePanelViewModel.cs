using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Input;
using Avalonia.Input;
using Microsoft.Extensions.Logging;
using ReactiveUI.Reactive;
using RikerCommander.Services.Abstractions.Archive;
using RikerCommander.Services.Abstractions.Models.Archive;
using RikerCommander.ViewModels.Interfaces.MainWindow.FilePanels;

namespace RikerCommander.ViewModels.Implementations.MainWindow;

public sealed class ArchivePanelViewModel : ViewModelBase, IVirtualPanelViewModel
{
    private readonly IArchiveService _archiveService;
    private readonly ILogger _logger;
    private readonly Action _close;
    private readonly Func<string> _getOutputDirectory;
    private IReadOnlyList<ArchiveEntryInfo> _archiveEntries = Array.Empty<ArchiveEntryInfo>();
    private CancellationTokenSource _loadingCancellation;
    private string _directory = string.Empty;
    private string _statusMessage;
    private bool _isLoading;
    private bool _closed;
    private ArchivePanelEntry _selectedEntry;

    public string ArchivePath { get; }
    public string DisplayPath => ArchivePath + Path.DirectorySeparatorChar +
                                 _directory.Replace('/', Path.DirectorySeparatorChar);
    public ObservableCollection<ArchivePanelEntry> Entries { get; } = new();
    public ObservableCollection<ArchivePanelEntry> SelectedEntries { get; } = new();
    public ArchivePanelEntry SelectedEntry
    {
        get => _selectedEntry;
        set => this.RaiseAndSetIfChanged(ref _selectedEntry, value);
    }
    public string StatusMessage
    {
        get => _statusMessage;
        private set => this.RaiseAndSetIfChanged(ref _statusMessage, value);
    }
    public bool IsLoading
    {
        get => _isLoading;
        private set => this.RaiseAndSetIfChanged(ref _isLoading, value);
    }

    public ICommand OpenCommand { get; }
    public ICommand ParentCommand { get; }
    public ICommand CloseCommand { get; }
    public ICommand RefreshCommand { get; }
    public ICommand ExtractCommand { get; }
    public ICommand ViewCommand { get; }
    public IReadOnlyList<VirtualPanelAction> Actions { get; }

    private const long MaximumViewBytes = 32L * 1024 * 1024;
    private readonly Func<string, string, Task<string>> _promptDestination;
    private readonly Func<string, Task> _showViewer;
    private readonly Func<string, Task<string>> _promptPassword;
    private string _password;

    public ArchivePanelViewModel(string archivePath, IArchiveService archiveService, ILogger logger,
        Action close, Func<string> getOutputDirectory,
        Func<string, string, Task<string>> promptDestination = null, Func<string, Task> showViewer = null,
        Func<string, Task<string>> promptPassword = null)
    {
        _promptDestination = promptDestination;
        _showViewer = showViewer;
        _promptPassword = promptPassword;
        ViewCommand = ReactiveCommand.CreateFromTask(ViewSelectedAsync);
        ArchivePath = archivePath;
        _archiveService = archiveService;
        _logger = logger;
        _close = close;
        _getOutputDirectory = getOutputDirectory;
        OpenCommand = ReactiveCommand.Create(OpenSelected);
        ParentCommand = ReactiveCommand.Create(GoToParent);
        CloseCommand = ReactiveCommand.Create(close);
        RefreshCommand = ReactiveCommand.CreateFromTask(LoadAsync);
        ExtractCommand = ReactiveCommand.CreateFromTask(ExtractSelectedAsync);
        Actions = Array.AsReadOnly(new[]
        {
            new VirtualPanelAction("View", ViewCommand, new KeyGesture(Key.F3)),
            new VirtualPanelAction("Refresh", RefreshCommand),
            new VirtualPanelAction("Extract selected", ExtractCommand, new KeyGesture(Key.F5))
        });
    }

    public async Task LoadAsync()
    {
        _loadingCancellation?.Cancel();
        using var cancellation = new CancellationTokenSource();
        _loadingCancellation = cancellation;
        IsLoading = true;
        _archiveEntries = Array.Empty<ArchiveEntryInfo>();
        SelectedEntries.Clear();
        SelectedEntry = null;
        Entries.Clear();
        StatusMessage = "Reading archive...";
        try
        {
            var entries = await LoadEntriesWithPasswordRetryAsync(cancellation.Token);
            cancellation.Token.ThrowIfCancellationRequested();
            if (_closed)
            {
                return;
            }
            // Validate all paths and implicit folders before exposing any archive entries.
            var paths = new Dictionary<string, bool>(StringComparer.Ordinal);
            foreach (var entry in entries)
            {
                var key = NormalizeKey(entry.Key);
                var parts = key.Split('/');
                var current = string.Empty;
                for (var index = 0; index < parts.Length; index++)
                {
                    current = current.Length == 0 ? parts[index] : current + "/" + parts[index];
                    var isDirectory = index < parts.Length - 1 || entry.IsDirectory;
                    if (paths.TryGetValue(current, out var existing) && existing != isDirectory)
                    {
                        throw new InvalidDataException($"Archive contains conflicting entries for '{current}'.");
                    }
                    paths[current] = isDirectory;
                }
            }
            _archiveEntries = entries;
            ShowDirectory(_directory);
        }
        catch (OperationCanceledException) when (cancellation.IsCancellationRequested)
        {
        }
        catch (Exception exception) when (exception is not OutOfMemoryException and not StackOverflowException and
                                          not AccessViolationException)
        {
            _logger.LogError(exception, "Unable to browse archive {ArchivePath}", ArchivePath);
            if (ReferenceEquals(_loadingCancellation, cancellation) && !_closed)
            {
                StatusMessage = $"Unable to open archive: {exception.Message}";
            }
        }
        finally
        {
            if (ReferenceEquals(_loadingCancellation, cancellation))
            {
                _loadingCancellation = null;
                IsLoading = false;
            }
        }
    }

    public void Cancel()
    {
        _closed = true;
        _loadingCancellation?.Cancel();
    }

    // AES-encrypted ZIPs can require a password just to parse their headers, not only to
    // decrypt content, so listing entries must be retried the same way extraction is.
    private async Task<IReadOnlyList<ArchiveEntryInfo>> LoadEntriesWithPasswordRetryAsync(
        CancellationToken cancellationToken)
    {
        try
        {
            return await Task.Run(
                () => _archiveService.ListEntriesAsync(ArchivePath, _password, cancellationToken),
                cancellationToken);
        }
        catch (Exception exception) when (IsPasswordRelated(exception) && _promptPassword is not null)
        {
            var password = await _promptPassword(
                $"'{Path.GetFileName(ArchivePath)}' is password protected. Enter the password to open it:");
            if (string.IsNullOrEmpty(password))
            {
                throw;
            }

            _password = password;
            return await Task.Run(
                () => _archiveService.ListEntriesAsync(ArchivePath, _password, cancellationToken),
                cancellationToken);
        }
    }

    private static bool IsPasswordRelated(Exception exception) =>
        exception is System.Security.Cryptography.CryptographicException ||
        (exception.Message?.Contains("password", StringComparison.OrdinalIgnoreCase) ?? false);

    private void OpenSelected()
    {
        if (IsLoading || SelectedEntry is null)
        {
            return;
        }
        if (SelectedEntry.IsParent)
        {
            GoToParent();
        }
        else if (SelectedEntry.IsDirectory)
        {
            ShowDirectory(SelectedEntry.Key);
        }
        else
        {
            ExplainReadOnly();
        }
    }

    public void ExplainReadOnly() =>
        StatusMessage = "Archive contents are read-only. Use Copy (F5) to extract to the other pane or View (F3) to read a file.";

    private void GoToParent()
    {
        if (string.IsNullOrEmpty(_directory))
        {
            _close();
            return;
        }
        if (!IsLoading)
        {
            var separator = _directory.LastIndexOf('/');
            ShowDirectory(separator < 0 ? string.Empty : _directory[..separator]);
        }
    }

    private void ShowDirectory(string directory)
    {
        var children = new Dictionary<string, ArchivePanelEntry>(StringComparer.Ordinal);
        var prefix = directory.Length == 0 ? string.Empty : directory + "/";
        foreach (var entry in _archiveEntries)
        {
            var key = NormalizeKey(entry.Key);
            if (!key.StartsWith(prefix, StringComparison.Ordinal) || key.Length <= prefix.Length)
            {
                continue;
            }
            var relative = key[prefix.Length..];
            var separator = relative.IndexOf('/');
            var name = separator < 0 ? relative : relative[..separator];
            var isDirectory = separator >= 0 || entry.IsDirectory;
            var childKey = prefix + name;
            children[childKey] = new ArchivePanelEntry(name, childKey, isDirectory, false, entry.Size);
        }

        _directory = directory;
        this.RaisePropertyChanged(nameof(DisplayPath));
        SelectedEntries.Clear();
        SelectedEntry = null;
        Entries.Clear();
        Entries.Add(new ArchivePanelEntry("[..]", string.Empty, true, true, 0));
        foreach (var child in children.Values.OrderByDescending(entry => entry.IsDirectory)
                     .ThenBy(entry => entry.Name, StringComparer.OrdinalIgnoreCase)
                     .ThenBy(entry => entry.Name, StringComparer.Ordinal))
        {
            Entries.Add(child);
        }
        StatusMessage = $"{children.Count} items - read-only archive";
    }

    public async Task ExtractSelectedAsync()
    {
        if (IsLoading)
        {
            return;
        }
        var selected = (SelectedEntries.Count > 0 ? SelectedEntries : new[] {SelectedEntry}.AsEnumerable())
            .Where(entry => entry is not null && !entry.IsParent && Entries.Contains(entry))
            .Distinct().ToArray();
        if (selected.Length == 0)
        {
            StatusMessage = "Select a file or folder to extract to the other pane.";
            return;
        }
        var copied = 0;
        IsLoading = true;
        try
        {
            var outputDirectory = _getOutputDirectory();
            if (_promptDestination is not null)
            {
                var prompt = selected.Length == 1 ? $"Copy '{selected[0].Name}' to:" : $"Copy {selected.Length} selected items to:";
                outputDirectory = await _promptDestination(prompt, outputDirectory);
                if (string.IsNullOrWhiteSpace(outputDirectory))
                {
                    StatusMessage = "Copy cancelled.";
                    return;
                }
            }
            var targets = new HashSet<string>(OperatingSystem.IsWindows()
                ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal);
            foreach (var entry in selected)
            {
                var target = Path.Combine(outputDirectory, entry.Name);
                if (File.Exists(target) || Directory.Exists(target))
                {
                    StatusMessage = $"Copy cancelled: '{target}' already exists. Nothing was copied or overwritten.";
                    return;
                }
                if (!targets.Add(target))
                {
                    StatusMessage = $"Copy cancelled: multiple selected items have the same destination '{target}'. Nothing was copied.";
                    return;
                }
            }
            var keys = selected.SelectMany(GetEntryKeys).Distinct(StringComparer.Ordinal).ToArray();
            Directory.CreateDirectory(outputDirectory);
            // Stage the entire batch before moving selected roots directly into the destination.
            var staging = Path.Combine(outputDirectory, ".rikercommander-extract-" + Guid.NewGuid().ToString("N"));
            try
            {
                await _archiveService.ExtractSelectedAsync(ArchivePath, staging, keys, _password);
                foreach (var entry in selected)
                {
                    var staged = Path.Combine(staging, entry.Key.Replace('/', Path.DirectorySeparatorChar));
                    if (!Directory.Exists(staged) && !File.Exists(staged))
                    {
                        throw new FileNotFoundException("The archive entry was not extracted.", entry.Key);
                    }
                }
                foreach (var entry in selected)
                {
                    var staged = Path.Combine(staging, entry.Key.Replace('/', Path.DirectorySeparatorChar));
                    var target = Path.Combine(outputDirectory, entry.Name);
                    if (entry.IsDirectory)
                    {
                        Directory.Move(staged, target);
                    }
                    else
                    {
                        File.Move(staged, target, false);
                    }
                    copied++;
                }
            }
            finally
            {
                TryDeleteDirectory(staging);
            }
            StatusMessage = selected.Length == 1
                ? $"Copied '{selected[0].Name}' to '{outputDirectory}'."
                : $"Copied {selected.Length} items to '{outputDirectory}'.";
        }
        catch (Exception exception) when (exception is not OutOfMemoryException and not StackOverflowException and
                                          not AccessViolationException)
        {
            _logger.LogError(exception, "Unable to extract from archive {ArchivePath}", ArchivePath);
            StatusMessage = copied == 0 ? $"Extraction failed: {exception.Message}"
                : $"Extraction failed after copying {copied} of {selected.Length} items: {exception.Message}";
        }
        finally
        {
            IsLoading = false;
        }
    }

    private string[] GetEntryKeys(ArchivePanelEntry selected) =>
        _archiveEntries.Where(entry =>
        {
            var key = NormalizeKey(entry.Key);
            return key == selected.Key || selected.IsDirectory &&
                key.StartsWith(selected.Key + "/", StringComparison.Ordinal);
        }).Select(entry => entry.Key).ToArray();

    public async Task ViewSelectedAsync()
    {
        if (IsLoading)
        {
            return;
        }
        var selected = SelectedEntry;
        if (selected is null || selected.IsParent || selected.IsDirectory)
        {
            StatusMessage = "Select a file inside the archive to view.";
            return;
        }
        if (selected.Size > MaximumViewBytes)
        {
            StatusMessage = $"'{selected.Name}' is larger than the {MaximumViewBytes / (1024 * 1024)} MiB view limit; copy it with F5 instead.";
            return;
        }
        if (_showViewer is null)
        {
            return;
        }
        IsLoading = true;
        var staging = Path.Combine(Path.GetTempPath(), "RikerCommanderArchiveView", Guid.NewGuid().ToString("N"));
        try
        {
            await _archiveService.ExtractSelectedAsync(ArchivePath, staging, GetEntryKeys(selected), _password);
            var staged = Path.Combine(staging, selected.Key.Replace('/', Path.DirectorySeparatorChar));
            if (!File.Exists(staged))
            {
                throw new FileNotFoundException("The archive entry was not extracted.", selected.Key);
            }
            File.SetAttributes(staged, File.GetAttributes(staged) | FileAttributes.ReadOnly);
            IsLoading = false;
            await _showViewer(staged);
        }
        catch (Exception exception) when (exception is not OutOfMemoryException and not StackOverflowException and
                                          not AccessViolationException)
        {
            _logger.LogError(exception, "Unable to view entry from archive {ArchivePath}", ArchivePath);
            StatusMessage = $"View failed: {exception.Message}";
        }
        finally
        {
            IsLoading = false;
            TryDeleteDirectory(staging);
        }
    }

    private static void TryDeleteDirectory(string directory)
    {
        try
        {
            if (!Directory.Exists(directory))
            {
                return;
            }
            foreach (var file in Directory.EnumerateFiles(directory, "*", SearchOption.AllDirectories))
            {
                File.SetAttributes(file, FileAttributes.Normal);
            }
            Directory.Delete(directory, true);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            // Left for OS temp cleanup.
        }
    }

    private static string NormalizeKey(string key)
    {
        var normalized = key?.Replace('\\', '/').TrimEnd('/');
        if (string.IsNullOrWhiteSpace(normalized) || normalized.StartsWith('/') || normalized.Contains(':') ||
            normalized.Split('/').Any(part => part is "" or "." or ".."))
        {
            throw new InvalidDataException($"Archive contains an invalid entry path: '{key}'.");
        }
        return normalized;
    }
}

public sealed record ArchivePanelEntry(string Name, string Key, bool IsDirectory, bool IsParent, long Size)
{
    public string FormattedSize => IsDirectory ? "<DIR>" : $"{Size:N0} B";
}
