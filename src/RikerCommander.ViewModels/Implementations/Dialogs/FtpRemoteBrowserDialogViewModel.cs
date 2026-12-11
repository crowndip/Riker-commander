using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Net;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Input;
using RikerCommander.ViewModels.Implementations.Dialogs.NavigationParameters;
using RikerCommander.ViewModels.Implementations.Dialogs.Results;
using RikerCommander.ViewModels.Implementations.Menu;
using ReactiveUI.Reactive;
using ReactiveUI.SourceGenerators;

namespace RikerCommander.ViewModels.Implementations.Dialogs;

/// <summary>
/// A bounded, managed FTP/explicit-FTPS/SFTP remote browser. Credentials are received
/// from the active in-memory session and are never written to configuration.
/// </summary>
public sealed partial class FtpRemoteBrowserDialogViewModel :
    ParameterizedDialogViewModelBaseAsync<FtpRemoteBrowserDialogResult, FtpRemoteBrowserNavigationParameter>,
    IDisposable
{
    private readonly List<FtpRemoteEntry> _allEntries = new();
    private CancellationTokenSource _operationCancellation;
    private Uri _rootUri;
    private NetworkCredential _credential;
    private string _destinationDirectory;
    private string _hostKeyFingerprint;

    public ObservableCollection<FtpRemoteEntry> Entries { get; } = new();

    [Reactive] private FtpRemoteEntry _selectedEntry;
    [Reactive] private Uri _currentUri;
    [Reactive] private bool _showHiddenFiles;
    [Reactive] private bool _isBusy;
    [Reactive] private string _statusMessage;

    public string CurrentLocation => CurrentUri?.AbsoluteUri ?? string.Empty;
    public string DestinationHint => string.IsNullOrWhiteSpace(_destinationDirectory)
        ? string.Empty
        : $"Downloads: {_destinationDirectory}";
    public string HiddenFilesButtonText => ShowHiddenFiles ? "Hide hidden files" : "Show hidden files";

    public ICommand RefreshCommand { get; }
    public ICommand ParentCommand { get; }
    public ICommand OpenCommand { get; }
    public ICommand DownloadCommand { get; }
    public ICommand ToggleHiddenFilesCommand { get; }
    public ICommand CloseBrowserCommand { get; }

    public FtpRemoteBrowserDialogViewModel()
    {
        RefreshCommand = ReactiveCommand.CreateFromTask(() => RefreshAsync());
        ParentCommand = ReactiveCommand.CreateFromTask(GoParentAsync);
        OpenCommand = ReactiveCommand.CreateFromTask(OpenSelectedAsync);
        DownloadCommand = ReactiveCommand.CreateFromTask(DownloadSelectedAsync);
        ToggleHiddenFilesCommand = ReactiveCommand.Create(ToggleHiddenFiles);
        CloseBrowserCommand = ReactiveCommand.Create(CloseBrowser);
    }

    public override async Task ActivateAsync(FtpRemoteBrowserNavigationParameter parameter,
        CancellationToken cancellationToken = default)
    {
        _rootUri = EnsureDirectoryUri(parameter.RootUri);
        CurrentUri = _rootUri;
        _credential = parameter.Credential;
        _destinationDirectory = parameter.DestinationDirectory;
        ShowHiddenFiles = parameter.ShowHiddenFiles;
        _hostKeyFingerprint = parameter.HostKeyFingerprint;
        this.RaisePropertyChanged(nameof(CurrentLocation));
        this.RaisePropertyChanged(nameof(DestinationHint));
        this.RaisePropertyChanged(nameof(HiddenFilesButtonText));
        await RefreshAsync(cancellationToken);
    }

    private Task RefreshAsync() => RefreshAsync(CancellationToken.None);

    private async Task RefreshAsync(CancellationToken externalCancellation)
    {
        CancelCurrentOperation();
        _operationCancellation = CancellationTokenSource.CreateLinkedTokenSource(externalCancellation);
        IsBusy = true;
        StatusMessage = $"Reading {CurrentUri?.Host}…";
        try
        {
            var entries = await FtpRemoteClient.ListDirectoryAsync(
                CurrentUri, _credential, _hostKeyFingerprint, _operationCancellation.Token);
            _allEntries.Clear();
            _allEntries.AddRange(entries);
            ApplyVisibilityFilter();
            StatusMessage = $"{Entries.Count} item(s). Credentials remain in memory only.";
        }
        catch (OperationCanceledException)
        {
            StatusMessage = "The remote operation was cancelled.";
        }
        catch (Exception exception)
        {
            StatusMessage = $"Unable to read the remote directory: {exception.Message}";
        }
        finally
        {
            IsBusy = false;
        }
    }

    private async Task GoParentAsync()
    {
        var parent = FtpRemoteClient.GetParentUri(CurrentUri, _rootUri);
        if (parent == CurrentUri)
        {
            StatusMessage = "This is the connection root.";
            return;
        }
        CurrentUri = parent;
        this.RaisePropertyChanged(nameof(CurrentLocation));
        await RefreshAsync();
    }

    private async Task OpenSelectedAsync()
    {
        if (SelectedEntry is null || !SelectedEntry.IsDirectory)
        {
            StatusMessage = "Select a directory to open.";
            return;
        }
        CurrentUri = FtpRemoteClient.GetChildUri(CurrentUri, SelectedEntry.Name, true);
        this.RaisePropertyChanged(nameof(CurrentLocation));
        await RefreshAsync();
    }

    private async Task DownloadSelectedAsync()
    {
        if (SelectedEntry is null || SelectedEntry.IsDirectory)
        {
            StatusMessage = "Select a file to download.";
            return;
        }
        if (string.IsNullOrWhiteSpace(_destinationDirectory) || !Directory.Exists(_destinationDirectory))
        {
            StatusMessage = "The local destination directory is unavailable.";
            return;
        }

        var destination = FtpRemoteClient.GetUniqueDestinationPath(_destinationDirectory, SelectedEntry.Name);
        var temporary = destination + $".rikercommander-{Guid.NewGuid():N}.tmp";
        IsBusy = true;
        StatusMessage = $"Downloading {SelectedEntry.Name}…";
        try
        {
            var uri = FtpRemoteClient.GetChildUri(CurrentUri, SelectedEntry.Name, false);
            await FtpRemoteClient.DownloadFileAsync(uri, temporary, _credential, _hostKeyFingerprint);
            File.Move(temporary, destination);
            StatusMessage = $"Downloaded to {destination}";
        }
        catch (Exception exception)
        {
            if (File.Exists(temporary))
            {
                File.Delete(temporary);
            }
            StatusMessage = $"Download failed: {exception.Message}";
        }
        finally
        {
            IsBusy = false;
        }
    }

    private void ToggleHiddenFiles()
    {
        ShowHiddenFiles = !ShowHiddenFiles;
        ApplyVisibilityFilter();
        this.RaisePropertyChanged(nameof(HiddenFilesButtonText));
        StatusMessage = ShowHiddenFiles ? "Remote hidden files are shown." : "Remote hidden files are hidden.";
    }

    private void ApplyVisibilityFilter()
    {
        var selectedName = SelectedEntry?.Name;
        Entries.Clear();
        foreach (var entry in _allEntries.Where(entry => ShowHiddenFiles || !entry.Name.StartsWith('.')))
        {
            Entries.Add(entry);
        }
        SelectedEntry = Entries.FirstOrDefault(entry => string.Equals(entry.Name, selectedName, StringComparison.Ordinal))
                        ?? Entries.FirstOrDefault();
    }

    private void CloseBrowser()
    {
        CancelCurrentOperation();
        Close(new FtpRemoteBrowserDialogResult(CurrentUri, ShowHiddenFiles));
    }

    private void CancelCurrentOperation()
    {
        _operationCancellation?.Cancel();
        _operationCancellation?.Dispose();
        _operationCancellation = null;
    }

    private static Uri EnsureDirectoryUri(Uri uri) => uri.AbsoluteUri.EndsWith('/')
        ? uri
        : new Uri(uri.AbsoluteUri + "/");

    public void Dispose() => CancelCurrentOperation();
}
