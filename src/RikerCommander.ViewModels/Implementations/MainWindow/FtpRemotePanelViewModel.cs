using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Net;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Input;
using RikerCommander.ViewModels.Implementations.Menu;
using ReactiveUI.Reactive;
using ReactiveUI.SourceGenerators;

namespace RikerCommander.ViewModels.Implementations.MainWindow;

/// <summary>
/// A managed FTP/explicit-FTPS/SFTP session hosted directly in one of the two
/// primary file-panel positions. Credentials are retained only by this live
/// view model and are discarded when the panel is disconnected.
/// </summary>
public sealed partial class FtpRemotePanelViewModel : ViewModelBase, IDisposable
{
    private readonly Uri _rootUri;
    private readonly NetworkCredential _credential;
    private readonly string _hostKeyFingerprint;
    private readonly Func<string> _destinationDirectoryProvider;
    private readonly Func<string> _uploadSourceProvider;
    private readonly Func<string, string, string, Task<string>> _promptAsync;
    private readonly Action _refreshDestination;
    private readonly Action _activateOwner;
    private readonly Action<bool> _hiddenFilesChanged;
    private readonly Action<Uri> _currentLocationChanged;
    private readonly Action _disconnectRequested;
    private readonly List<FtpRemoteEntry> _allEntries = new();
    private CancellationTokenSource _operationCancellation;
    private int _creatingDirectory;

    public ObservableCollection<FtpRemoteEntry> Entries { get; } = new();

    [Reactive] private FtpRemoteEntry _selectedEntry;
    [Reactive(SetModifier = AccessModifier.Private)] private Uri _currentUri;
    [Reactive(SetModifier = AccessModifier.Private)] private bool _showHiddenFiles;
    [Reactive(SetModifier = AccessModifier.Private)] private bool _isBusy;
    [Reactive(SetModifier = AccessModifier.Private)] private string _statusMessage;

    public string CurrentLocation => CurrentUri?.AbsoluteUri ?? string.Empty;
    public string ConnectionLabel => _rootUri.Scheme == PortConnectionProtocol.Scheme
        ? "PORT / direct peer"
        : "FTP / FTPS / SFTP";
    public string DestinationHint
    {
        get
        {
            var destination = _destinationDirectoryProvider?.Invoke();
            return string.IsNullOrWhiteSpace(destination) ? "Local target unavailable" : $"F5/download target: {destination}";
        }
    }
    public string UploadHint
    {
        get
        {
            var source = _uploadSourceProvider?.Invoke();
            return string.IsNullOrWhiteSpace(source) ? "Select a local file to upload" : $"Upload source: {source}";
        }
    }
    public string HiddenFilesButtonText => ShowHiddenFiles ? "Hide hidden files" : "Show hidden files";

    public ICommand ActivateCommand { get; }
    public ICommand RefreshCommand { get; }
    public ICommand ParentCommand { get; }
    public ICommand OpenCommand { get; }
    public ICommand DownloadCommand { get; }
    public ICommand UploadCommand { get; }
    public ICommand CreateDirectoryCommand { get; }
    public ICommand RenameCommand { get; }
    public ICommand DeleteCommand { get; }
    public ICommand ToggleHiddenFilesCommand { get; }
    public ICommand DisconnectCommand { get; }

    public FtpRemotePanelViewModel(Uri rootUri, NetworkCredential credential,
        string hostKeyFingerprint, Func<string> destinationDirectoryProvider,
        Func<string> uploadSourceProvider, Func<string, string, string, Task<string>> promptAsync,
        Action refreshDestination, Action activateOwner, bool showHiddenFiles,
        Action<bool> hiddenFilesChanged, Action<Uri> currentLocationChanged,
        Action disconnectRequested)
    {
        _rootUri = EnsureDirectoryUri(rootUri ?? throw new ArgumentNullException(nameof(rootUri)));
        _credential = credential ?? throw new ArgumentNullException(nameof(credential));
        _hostKeyFingerprint = hostKeyFingerprint;
        _destinationDirectoryProvider = destinationDirectoryProvider;
        _uploadSourceProvider = uploadSourceProvider;
        _promptAsync = promptAsync;
        _refreshDestination = refreshDestination;
        _activateOwner = activateOwner;
        _hiddenFilesChanged = hiddenFilesChanged;
        _currentLocationChanged = currentLocationChanged;
        _disconnectRequested = disconnectRequested;
        CurrentUri = _rootUri;
        ShowHiddenFiles = showHiddenFiles;

        ActivateCommand = ReactiveCommand.Create(ActivateOwner);
        RefreshCommand = ReactiveCommand.CreateFromTask(RefreshAsync);
        ParentCommand = ReactiveCommand.CreateFromTask(GoParentAsync);
        OpenCommand = ReactiveCommand.CreateFromTask(OpenSelectedAsync);
        DownloadCommand = ReactiveCommand.CreateFromTask(DownloadSelectedAsync);
        UploadCommand = ReactiveCommand.CreateFromTask(UploadSelectedLocalFileAsync);
        CreateDirectoryCommand = ReactiveCommand.CreateFromTask(CreateDirectoryAsync);
        RenameCommand = ReactiveCommand.CreateFromTask(RenameSelectedAsync);
        DeleteCommand = ReactiveCommand.CreateFromTask(DeleteSelectedAsync);
        ToggleHiddenFilesCommand = ReactiveCommand.Create(ToggleHiddenFiles);
        DisconnectCommand = ReactiveCommand.Create(RequestDisconnect);
    }

    public Task InitializeAsync(CancellationToken cancellationToken = default) =>
        RefreshCoreAsync(cancellationToken, true);

    public void SetShowHiddenFiles(bool value)
    {
        if (ShowHiddenFiles == value)
        {
            return;
        }

        ShowHiddenFiles = value;
        ApplyVisibilityFilter();
        this.RaisePropertyChanged(nameof(HiddenFilesButtonText));
        StatusMessage = ShowHiddenFiles ? "Remote hidden files are shown." : "Remote hidden files are hidden.";
        _hiddenFilesChanged?.Invoke(value);
    }

    private void ActivateOwner()
    {
        _activateOwner?.Invoke();
        this.RaisePropertyChanged(nameof(DestinationHint));
        this.RaisePropertyChanged(nameof(UploadHint));
    }

    private Task RefreshAsync() => RefreshCoreAsync(CancellationToken.None, false);

    private async Task RefreshCoreAsync(CancellationToken externalCancellation, bool throwOnFailure)
    {
        CancelCurrentOperation();
        _operationCancellation = CancellationTokenSource.CreateLinkedTokenSource(externalCancellation);
        IsBusy = true;
        StatusMessage = $"Reading {CurrentUri.Host}…";
        try
        {
            var entries = await FtpRemoteClient.ListDirectoryAsync(
                CurrentUri, _credential, _hostKeyFingerprint, _operationCancellation.Token);
            _allEntries.Clear();
            _allEntries.AddRange(entries);
            ApplyVisibilityFilter();
            StatusMessage = $"{Entries.Count} item(s). Session credentials remain in memory only.";
        }
        catch (OperationCanceledException) when (!throwOnFailure)
        {
            StatusMessage = "The remote operation was cancelled.";
        }
        catch (Exception exception)
        {
            StatusMessage = $"Unable to read the remote directory: {exception.Message}";
            if (throwOnFailure)
            {
                throw;
            }
        }
        finally
        {
            IsBusy = false;
        }
    }

    private async Task GoParentAsync()
    {
        ActivateOwner();
        var parent = FtpRemoteClient.GetParentUri(CurrentUri, _rootUri);
        if (parent == CurrentUri)
        {
            StatusMessage = "This is the connection root.";
            return;
        }

        CurrentUri = parent;
        this.RaisePropertyChanged(nameof(CurrentLocation));
        _currentLocationChanged?.Invoke(CurrentUri);
        await RefreshAsync();
    }

    private async Task OpenSelectedAsync()
    {
        ActivateOwner();
        if (SelectedEntry is null || !SelectedEntry.IsDirectory)
        {
            StatusMessage = "Select a directory to open.";
            return;
        }

        CurrentUri = FtpRemoteClient.GetChildUri(CurrentUri, SelectedEntry.Name, true);
        this.RaisePropertyChanged(nameof(CurrentLocation));
        _currentLocationChanged?.Invoke(CurrentUri);
        await RefreshAsync();
    }

    private async Task DownloadSelectedAsync()
    {
        ActivateOwner();
        if (SelectedEntry is null || SelectedEntry.IsDirectory)
        {
            StatusMessage = "Select a file to download.";
            return;
        }

        var destinationDirectory = _destinationDirectoryProvider?.Invoke();
        if (string.IsNullOrWhiteSpace(destinationDirectory) || !Directory.Exists(destinationDirectory))
        {
            StatusMessage = "The opposite local panel is unavailable.";
            return;
        }

        CancelCurrentOperation();
        _operationCancellation = new CancellationTokenSource();
        var destination = FtpRemoteClient.GetUniqueDestinationPath(destinationDirectory, SelectedEntry.Name);
        var temporary = destination + $".rikercommander-{Guid.NewGuid():N}.tmp";
        IsBusy = true;
        StatusMessage = $"Downloading {SelectedEntry.Name}…";
        try
        {
            var uri = FtpRemoteClient.GetChildUri(CurrentUri, SelectedEntry.Name, false);
            await FtpRemoteClient.DownloadFileAsync(uri, temporary, _credential, _hostKeyFingerprint,
                _operationCancellation.Token);
            File.Move(temporary, destination);
            StatusMessage = $"Downloaded to {destination}";
            _refreshDestination?.Invoke();
        }
        catch (OperationCanceledException)
        {
            DeleteTemporaryFile(temporary);
            StatusMessage = "The download was cancelled.";
        }
        catch (Exception exception)
        {
            DeleteTemporaryFile(temporary);
            StatusMessage = $"Download failed: {exception.Message}";
        }
        finally
        {
            IsBusy = false;
        }
    }

    private async Task UploadSelectedLocalFileAsync()
    {
        ActivateOwner();
        var source = _uploadSourceProvider?.Invoke();
        if (string.IsNullOrWhiteSpace(source) || !File.Exists(source))
        {
            StatusMessage = "Select one local file in the opposite panel before uploading.";
            return;
        }

        string remoteName;
        Uri destination;
        try
        {
            remoteName = RemoteMutationPlanner.GetUniqueName(_allEntries, Path.GetFileName(source));
            destination = FtpRemoteClient.GetChildUri(CurrentUri, remoteName, false);
        }
        catch (Exception exception) when (exception is InvalidDataException or IOException)
        {
            StatusMessage = exception.Message;
            return;
        }
        await RunMutationAsync($"Uploading {Path.GetFileName(source)}…", async cancellationToken =>
        {
            await FtpRemoteClient.UploadFileAsync(destination, source, _credential, _hostKeyFingerprint,
                cancellationToken);
            return $"Uploaded as {remoteName}.";
        });
    }

    private async Task CreateDirectoryAsync()
    {
        if (Interlocked.CompareExchange(ref _creatingDirectory, 1, 0) != 0)
        {
            StatusMessage = "A remote directory creation is already in progress.";
            return;
        }

        try
        {
            ActivateOwner();
            var value = await PromptAsync("Create remote directory", "Directory name:", "New folder");
            if (value is null)
            {
                return;
            }

            string name;
            try
            {
                name = RemoteMutationPlanner.NormalizeEntryName(value);
                RemoteMutationPlanner.EnsureNameAvailable(_allEntries, name);
            }
            catch (Exception exception) when (exception is InvalidDataException or IOException)
            {
                StatusMessage = exception.Message;
                return;
            }

            var uri = FtpRemoteClient.GetChildUri(CurrentUri, name, true);
            await RunMutationAsync($"Creating {name}…", async cancellationToken =>
            {
                await FtpRemoteClient.CreateDirectoryAsync(uri, _credential, _hostKeyFingerprint, cancellationToken);
                return $"Created directory {name}.";
            });
        }
        finally
        {
            Interlocked.Exchange(ref _creatingDirectory, 0);
        }
    }

    private async Task RenameSelectedAsync()
    {
        ActivateOwner();
        if (SelectedEntry is null)
        {
            StatusMessage = "Select a remote file or directory to rename.";
            return;
        }

        var value = await PromptAsync("Rename remote item", "New name:", SelectedEntry.Name);
        if (value is null)
        {
            return;
        }

        string name;
        try
        {
            name = RemoteMutationPlanner.NormalizeEntryName(value);
            if (string.Equals(name, SelectedEntry.Name, StringComparison.Ordinal))
            {
                StatusMessage = "The remote name is unchanged.";
                return;
            }
            RemoteMutationPlanner.EnsureNameAvailable(_allEntries, name);
        }
        catch (Exception exception) when (exception is InvalidDataException or IOException)
        {
            StatusMessage = exception.Message;
            return;
        }

        var source = FtpRemoteClient.GetChildUri(CurrentUri, SelectedEntry.Name, SelectedEntry.IsDirectory);
        var target = FtpRemoteClient.GetChildUri(CurrentUri, name, SelectedEntry.IsDirectory);
        await RunMutationAsync($"Renaming {SelectedEntry.Name}…", async cancellationToken =>
        {
            await FtpRemoteClient.RenameAsync(source, target, _credential, _hostKeyFingerprint, cancellationToken);
            return $"Renamed to {name}.";
        });
    }

    private async Task DeleteSelectedAsync()
    {
        ActivateOwner();
        if (SelectedEntry is null)
        {
            StatusMessage = "Select a remote file or empty directory to delete.";
            return;
        }

        var selected = SelectedEntry;
        var confirmation = await PromptAsync("Delete remote item",
            $"Type the exact name to delete '{selected.Name}':", string.Empty);
        if (!string.Equals(confirmation, selected.Name, StringComparison.Ordinal))
        {
            StatusMessage = confirmation is null ? "Delete cancelled." : "Delete confirmation did not match.";
            return;
        }

        var uri = FtpRemoteClient.GetChildUri(CurrentUri, selected.Name, selected.IsDirectory);
        await RunMutationAsync($"Deleting {selected.Name}…", async cancellationToken =>
        {
            await FtpRemoteClient.DeleteAsync(uri, selected.IsDirectory, _credential, _hostKeyFingerprint,
                cancellationToken);
            return $"Deleted {selected.Name}.";
        });
    }

    private async Task RunMutationAsync(string busyMessage,
        Func<CancellationToken, Task<string>> operation)
    {
        CancelCurrentOperation();
        _operationCancellation = new CancellationTokenSource();
        IsBusy = true;
        StatusMessage = busyMessage;
        try
        {
            var completedMessage = await operation(_operationCancellation.Token);
            await RefreshCoreAsync(CancellationToken.None, true);
            StatusMessage = completedMessage;
        }
        catch (OperationCanceledException)
        {
            StatusMessage = "The remote operation was cancelled.";
        }
        catch (Exception exception)
        {
            StatusMessage = $"Remote operation failed: {exception.Message}";
        }
        finally
        {
            IsBusy = false;
        }
    }

    private Task<string> PromptAsync(string title, string prompt, string initialValue) =>
        _promptAsync?.Invoke(title, prompt, initialValue) ?? Task.FromResult<string>(null);

    private void ToggleHiddenFiles() => SetShowHiddenFiles(!ShowHiddenFiles);

    private void ApplyVisibilityFilter()
    {
        var selectedName = SelectedEntry?.Name;
        var visibleEntries = FtpRemotePanelProjection.Filter(_allEntries, ShowHiddenFiles);
        Entries.Clear();
        foreach (var entry in visibleEntries)
        {
            Entries.Add(entry);
        }

        SelectedEntry = Entries.FirstOrDefault(entry => string.Equals(entry.Name, selectedName, StringComparison.Ordinal))
                        ?? Entries.FirstOrDefault();
    }

    private void RequestDisconnect()
    {
        CancelCurrentOperation();
        _disconnectRequested?.Invoke();
    }

    private void CancelCurrentOperation()
    {
        _operationCancellation?.Cancel();
        _operationCancellation?.Dispose();
        _operationCancellation = null;
    }

    private static void DeleteTemporaryFile(string path)
    {
        try
        {
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }
        catch (IOException)
        {
            // Best-effort cleanup. A unique temporary name is never exposed as a committed download.
        }
        catch (UnauthorizedAccessException)
        {
            // Best-effort cleanup.
        }
    }

    private static Uri EnsureDirectoryUri(Uri uri) => uri.AbsoluteUri.EndsWith('/')
        ? uri
        : new Uri(uri.AbsoluteUri + "/");

    public void Dispose()
    {
        CancelCurrentOperation();
        _credential.Password = string.Empty;
    }
}

public static class FtpRemotePanelProjection
{
    public static IReadOnlyList<FtpRemoteEntry> Filter(IEnumerable<FtpRemoteEntry> entries, bool showHiddenFiles) =>
        (entries ?? Array.Empty<FtpRemoteEntry>())
        .Where(entry => entry is not null && (showHiddenFiles || !entry.Name.StartsWith(".", StringComparison.Ordinal)))
        .ToArray();
}

public static class RemoteMutationPlanner
{
    public static string NormalizeEntryName(string value)
    {
        var name = value?.Trim() ?? string.Empty;
        if (string.IsNullOrWhiteSpace(name) || name is "." or ".." ||
            name.Contains('/') || name.Contains('\\') || name.Contains('\0') ||
            name.Contains('\r') || name.Contains('\n'))
        {
            throw new InvalidDataException("Enter one safe remote item name without path separators.");
        }
        return name;
    }

    public static void EnsureNameAvailable(IEnumerable<FtpRemoteEntry> entries, string name)
    {
        name = NormalizeEntryName(name);
        if ((entries ?? Array.Empty<FtpRemoteEntry>()).Any(entry =>
                string.Equals(entry.Name, name, StringComparison.OrdinalIgnoreCase)))
        {
            throw new IOException($"A remote item named '{name}' already exists.");
        }
    }

    public static string GetUniqueName(IEnumerable<FtpRemoteEntry> entries, string requestedName)
    {
        var name = NormalizeEntryName(requestedName);
        var names = new HashSet<string>((entries ?? Array.Empty<FtpRemoteEntry>()).Select(entry => entry.Name),
            StringComparer.OrdinalIgnoreCase);
        if (!names.Contains(name))
        {
            return name;
        }

        var stem = Path.GetFileNameWithoutExtension(name);
        var extension = Path.GetExtension(name);
        for (var index = 1; index < 10_000; index++)
        {
            var candidate = $"{stem} ({index}){extension}";
            if (!names.Contains(candidate))
            {
                return candidate;
            }
        }
        throw new IOException($"Unable to allocate a remote name for '{name}'.");
    }
}
