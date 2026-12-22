using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Input;
using RikerCommander.Services.Abstractions;
using RikerCommander.Services.Abstractions.Models.Checksums;
using RikerCommander.ViewModels.Implementations.Dialogs.NavigationParameters;
using RikerCommander.ViewModels.Implementations.Menu;
using RikerCommander.ViewModels.Services.Interfaces;
using ReactiveUI.Binding.Reactive;
using ReactiveUI.Reactive;

namespace RikerCommander.ViewModels.Implementations.Dialogs;

public sealed class ChecksumDialogViewModel :
    ParameterizedDialogViewModelBase<ChecksumNavigationParameter>
{
    private readonly IChecksumService _checksumService;
    private readonly ISystemDialogService _systemDialogService;
    private IReadOnlyList<string> _selectedFiles = Array.Empty<string>();
    private string _currentDirectory;
    private string _manifestDirectory = string.Empty;
    private bool _includeSubdirectories = true;
    private bool _hasSelectedDirectories;
    private ChecksumAlgorithm _selectedAlgorithm = ChecksumAlgorithm.Crc32;
    private string _manifestFileName = "checksums.sfv";
    private string _statusMessage = string.Empty;
    private string _currentFileName = string.Empty;
    private double _progress;
    private bool _isBusy;
    private bool _isVerificationMode;
    private CancellationTokenSource _cancellation;

    public ChecksumDialogViewModel(
        IChecksumService checksumService,
        ISystemDialogService systemDialogService = null)
    {
        _checksumService = checksumService;
        _systemDialogService = systemDialogService;
        Items = new ObservableCollection<ChecksumDisplayItem>();
        Algorithms = Enum.GetValues(typeof(ChecksumAlgorithm))
            .Cast<ChecksumAlgorithm>()
            .ToArray();

        var canRun = this.WhenAnyValue(viewModel => viewModel.IsBusy, busy => !busy);
        CalculateCommand = ReactiveCommand.CreateFromTask(
            () => RunAsync(CalculateAsync),
            canRun);
        CreateManifestCommand = ReactiveCommand.CreateFromTask(
            () => RunAsync(CreateManifestAsync),
            canRun);
        BrowseManifestDirectoryCommand = ReactiveCommand.CreateFromTask(SelectManifestDirectoryAsync);
        VerifyManifestCommand = ReactiveCommand.CreateFromTask(
            () => RunAsync(VerifyManifestAsync),
            canRun);
        CancelWorkCommand = ReactiveCommand.Create(CancelWork);
    }

    public ObservableCollection<ChecksumDisplayItem> Items { get; }

    public IReadOnlyList<ChecksumAlgorithm> Algorithms { get; }

    public ICommand CalculateCommand { get; }

    public ICommand CreateManifestCommand { get; }

    public ICommand BrowseManifestDirectoryCommand { get; }

    public ICommand VerifyManifestCommand { get; }

    public ICommand CancelWorkCommand { get; }

    public ChecksumAlgorithm SelectedAlgorithm
    {
        get => _selectedAlgorithm;
        set
        {
            if (_selectedAlgorithm == value)
            {
                return;
            }

            var previousExtension = GetManifestExtension(_selectedAlgorithm);
            this.RaiseAndSetIfChanged(ref _selectedAlgorithm, value);
            if (ManifestFileName.EndsWith(previousExtension, StringComparison.OrdinalIgnoreCase))
            {
                ManifestFileName = Path.ChangeExtension(
                    ManifestFileName,
                    GetManifestExtension(value));
            }
        }
    }

    public string ManifestFileName
    {
        get => _manifestFileName;
        set => this.RaiseAndSetIfChanged(ref _manifestFileName, value);
    }

    public string StatusMessage
    {
        get => _statusMessage;
        private set => this.RaiseAndSetIfChanged(ref _statusMessage, value);
    }

    public string CurrentFileName
    {
        get => _currentFileName;
        private set => this.RaiseAndSetIfChanged(ref _currentFileName, value);
    }

    public double Progress
    {
        get => _progress;
        private set => this.RaiseAndSetIfChanged(ref _progress, value);
    }

    public bool IsBusy
    {
        get => _isBusy;
        private set => this.RaiseAndSetIfChanged(ref _isBusy, value);
    }

    public bool IsVerificationMode
    {
        get => _isVerificationMode;
        private set
        {
            if (_isVerificationMode == value)
            {
                return;
            }

            this.RaiseAndSetIfChanged(ref _isVerificationMode, value);
            this.RaisePropertyChanged(nameof(IsCreationMode));
        }
    }

    public bool IsCreationMode => !IsVerificationMode;

    public bool IncludeSubdirectories
    {
        get => _includeSubdirectories;
        set => this.RaiseAndSetIfChanged(ref _includeSubdirectories, value);
    }

    public bool HasSelectedDirectories
    {
        get => _hasSelectedDirectories;
        private set => this.RaiseAndSetIfChanged(ref _hasSelectedDirectories, value);
    }

    public string ManifestDirectory
    {
        get => _manifestDirectory;
        set => this.RaiseAndSetIfChanged(ref _manifestDirectory, value);
    }

    public override void Activate(ChecksumNavigationParameter parameter)
    {
        _currentDirectory = parameter?.CurrentDirectory;
        ManifestDirectory = _currentDirectory ?? string.Empty;
        _selectedFiles = parameter?.SelectedFiles ?? Array.Empty<string>();
        IncludeSubdirectories = true;
        HasSelectedDirectories = _selectedFiles.Any(Directory.Exists);
        IsVerificationMode = parameter?.VerificationMode == true;
        Items.Clear();
        foreach (var file in _selectedFiles)
        {
            Items.Add(new ChecksumDisplayItem
            {
                FilePath = file,
                FileName = Path.GetFileName(file),
                Message = "Ready"
            });
        }

        if (_selectedFiles.Count == 1 && IsManifest(_selectedFiles[0]))
        {
            ManifestFileName = Path.GetFileName(_selectedFiles[0]);
        }

        var selectedDirectoryCount = _selectedFiles.Count(Directory.Exists);
        var selectedFileCount = _selectedFiles.Count - selectedDirectoryCount;
        StatusMessage = _selectedFiles.Count == 0
            ? "Select one or more files before opening the checksum tool."
            : selectedDirectoryCount == 0
                ? $"{_selectedFiles.Count} file(s) selected."
                : $"{selectedFileCount} file(s) and {selectedDirectoryCount} folder(s) selected.";
        if (IsVerificationMode)
        {
            _ = RunAsync(VerifyManifestAsync);
        }
    }

    private async Task RunAsync(Func<CancellationToken, Task> operation)
    {
        _cancellation?.Dispose();
        _cancellation = new CancellationTokenSource();
        Progress = 0;
        CurrentFileName = string.Empty;
        IsBusy = true;
        try
        {
            await operation(_cancellation.Token);
            Progress = 100;
        }
        catch (OperationCanceledException)
        {
            StatusMessage = "Operation cancelled.";
        }
        catch (Exception exception)
        {
            StatusMessage = exception.Message;
        }
        finally
        {
            IsBusy = false;
        }
    }

    private async Task CalculateAsync(CancellationToken cancellationToken)
    {
        var selection = await EnumerateSelectedFilesAsync(cancellationToken);
        Items.Clear();
        for (var index = 0; index < selection.Files.Count; index++)
        {
            var file = selection.Files[index];
            cancellationToken.ThrowIfCancellationRequested();
            var currentIndex = index;
            var hash = await _checksumService.ComputeHashAsync(
                file,
                SelectedAlgorithm,
                cancellationToken,
                CreateProgressReporter(progress =>
                    (currentIndex + progress.Fraction) / selection.Files.Count));
            Items.Add(new ChecksumDisplayItem
            {
                FilePath = file,
                FileName = Path.GetFileName(file),
                Hash = hash,
                Message = "Calculated"
            });
        }

        StatusMessage = $"Calculated {SelectedAlgorithm} for {Items.Count} file(s).";
        AppendScanStatus(selection);
    }

    private async Task CreateManifestAsync(CancellationToken cancellationToken)
    {
        var selection = await EnumerateSelectedFilesAsync(cancellationToken);
        if (selection.SkippedEntries > 0 || selection.IsTruncated)
        {
            throw new InvalidOperationException(
                $"Cannot create a complete manifest: {selection.SkippedEntries} entries were skipped" +
                (selection.IsTruncated ? $" and the scan reached the {FileSystemAnalysis.DefaultMaximumEntries:N0}-entry limit." : "."));
        }

        var manifestPath = GetManifestPath();
        var result = await _checksumService.CreateManifestAsync(
            selection.Files,
            manifestPath,
            SelectedAlgorithm,
            cancellationToken,
            CreateProgressReporter(progress => progress.Fraction));
        StatusMessage = $"Created {result.ManifestPath} with {result.EntriesWritten} entries.";
    }

    private async Task<FileSystemFilesResult> EnumerateSelectedFilesAsync(CancellationToken cancellationToken)
    {
        var selection = await Task.Run(
            () => FileSystemAnalysis.EnumerateFiles(
                _selectedFiles,
                IncludeSubdirectories,
                FileSystemAnalysis.DefaultMaximumEntries,
                cancellationToken),
            cancellationToken);
        if (selection.Files.Count == 0)
        {
            throw new InvalidOperationException("The selection contains no accessible files to checksum.");
        }

        return selection;
    }

    private void AppendScanStatus(FileSystemFilesResult selection)
    {
        if (selection.SkippedEntries > 0 || selection.IsTruncated)
        {
            StatusMessage += $" Scan incomplete: {selection.SkippedEntries} entries skipped" +
                             (selection.IsTruncated
                                 ? $"; stopped at {FileSystemAnalysis.DefaultMaximumEntries:N0} entries."
                                 : ".");
        }
    }

    private async Task VerifyManifestAsync(CancellationToken cancellationToken)
    {
        var manifestPaths = _selectedFiles.Where(IsManifest).ToArray();
        if (manifestPaths.Length == 0)
        {
            if (IsVerificationMode)
            {
                throw new InvalidOperationException("Select one or more supported checksum manifest files to verify.");
            }

            manifestPaths = new[] {GetManifestPath()};
        }

        Items.Clear();
        var results = new List<ChecksumVerificationResult>();
        for (var index = 0; index < manifestPaths.Length; index++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var manifestIndex = index;
            var manifestResults = await _checksumService.VerifyManifestAsync(
                manifestPaths[manifestIndex],
                cancellationToken,
                CreateProgressReporter(progress =>
                    (manifestIndex + progress.Fraction) / manifestPaths.Length));
            results.AddRange(manifestResults);
        }

        foreach (var result in results)
        {
            Items.Add(new ChecksumDisplayItem
            {
                FilePath = result.FullPath,
                FileName = result.RelativePath,
                Hash = result.ActualHash ?? result.ExpectedHash,
                Status = result.Status,
                Message = result.Message
            });
        }

        var verified = results.Count(result => result.Status == ChecksumVerificationStatus.Verified);
        var failed = results.Count - verified;
        StatusMessage = failed == 0
            ? $"Verified all {verified} file(s) in {manifestPaths.Length} manifest(s)."
            : $"Verified {verified}; {failed} missing, changed, or rejected across {manifestPaths.Length} manifest(s).";
    }

    private async Task SelectManifestDirectoryAsync()
    {
        if (_systemDialogService is null)
        {
            throw new InvalidOperationException("The folder picker is unavailable.");
        }

        var directory = await _systemDialogService.GetDirectoryAsync(ManifestDirectory);
        if (!string.IsNullOrWhiteSpace(directory))
        {
            ManifestDirectory = directory;
        }
    }

    private string GetManifestPath()
    {
        if (string.IsNullOrWhiteSpace(ManifestDirectory) || !Directory.Exists(ManifestDirectory))
        {
            throw new InvalidOperationException("Choose an existing directory for the checksum manifest.");
        }

        if (string.IsNullOrWhiteSpace(ManifestFileName)
            || Path.GetFileName(ManifestFileName) != ManifestFileName)
        {
            throw new InvalidOperationException("Enter a manifest file name without a directory path.");
        }

        return Path.Combine(ManifestDirectory, ManifestFileName);
    }

    private void CancelWork() => _cancellation?.Cancel();

    private IProgress<ChecksumProgress> CreateProgressReporter(
        Func<ChecksumProgress, double> getFraction) =>
        new Progress<ChecksumProgress>(progress =>
        {
            Progress = Math.Max(
                Progress,
                Math.Clamp(getFraction(progress) * 100, 0, 100));
            CurrentFileName = Path.GetFileName(progress.FilePath);
        });

    private static bool IsManifest(string filePath) =>
        filePath.EndsWith(".sfv", StringComparison.OrdinalIgnoreCase)
        || filePath.EndsWith(".md5", StringComparison.OrdinalIgnoreCase)
        || filePath.EndsWith(".sha", StringComparison.OrdinalIgnoreCase)
        || filePath.EndsWith(".sha1", StringComparison.OrdinalIgnoreCase)
        || filePath.EndsWith(".sha256", StringComparison.OrdinalIgnoreCase)
        || filePath.EndsWith(".sha512", StringComparison.OrdinalIgnoreCase);

    private static string GetManifestExtension(ChecksumAlgorithm algorithm) => algorithm switch
    {
        ChecksumAlgorithm.Crc32 => ".sfv",
        ChecksumAlgorithm.Md5 => ".md5",
        ChecksumAlgorithm.Sha1 => ".sha1",
        ChecksumAlgorithm.Sha256 => ".sha256",
        ChecksumAlgorithm.Sha512 => ".sha512",
        _ => throw new ArgumentOutOfRangeException(nameof(algorithm), algorithm, null)
    };
}
