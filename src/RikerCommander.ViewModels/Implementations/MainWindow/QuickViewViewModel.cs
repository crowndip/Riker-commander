using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Input;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using RikerCommander.Extensions;
using RikerCommander.Services.Abstractions;
using RikerCommander.Services.Abstractions.Models.Viewer;
using RikerCommander.ViewModels.Interfaces.MainWindow.FilePanels;
using RikerCommander.ViewModels.Interfaces.MainWindow.FilePanels.Nodes;
using RikerCommander.ViewModels.Services.Interfaces;
using ReactiveUI.Reactive;

namespace RikerCommander.ViewModels.Implementations.MainWindow;

/// <summary>
/// Total Commander-style Quick View state. The selected file in the active panel
/// is rendered in the opposite panel and is refreshed as the cursor changes.
/// </summary>
public sealed class QuickViewViewModel : ViewModelBase, IDisposable
{
    private const int PageSize = 256 * 1024;
    private const long MaximumImageBytes = 50L * 1024 * 1024;

    private static readonly HashSet<string> ImageExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".bmp", ".gif", ".ico", ".jpeg", ".jpg", ".png", ".tif", ".tiff", ".webp"
    };

    private readonly IFilesOperationsMediator _filesOperationsMediator;
    private readonly IFileViewerService _fileViewerService;
    private IFilesPanelViewModel _observedPanel;
    private CancellationTokenSource _cancellation;
    private FileViewerPage _page;
    private FileViewerMode _mode = FileViewerMode.Text;
    private IImage _previewImage;
    private string _filePath = string.Empty;
    private string _fileName = string.Empty;
    private string _content = string.Empty;
    private string _statusMessage = "Select one file in the active panel.";
    private bool _isVisible;
    private bool _isImagePreview;
    private bool _isBusy;
    private long _loadGeneration;

    public QuickViewViewModel(
        IFilesOperationsMediator filesOperationsMediator,
        IFileViewerService fileViewerService)
    {
        _filesOperationsMediator = filesOperationsMediator ??
                                   throw new ArgumentNullException(nameof(filesOperationsMediator));
        _fileViewerService = fileViewerService ?? throw new ArgumentNullException(nameof(fileViewerService));

        PreviousPageCommand = ReactiveCommand.CreateFromTask(PreviousPageAsync);
        NextPageCommand = ReactiveCommand.CreateFromTask(NextPageAsync);
        ReloadCommand = ReactiveCommand.CreateFromTask(RefreshAsync);
        CloseCommand = ReactiveCommand.Create(Close);

        _filesOperationsMediator.ActiveFilesPanelChanged += OnActiveFilesPanelChanged;
        _filesOperationsMediator.QuickViewChanged += OnQuickViewChanged;
        ObserveActivePanel();
    }

    public ICommand PreviousPageCommand { get; }

    public ICommand NextPageCommand { get; }

    public ICommand ReloadCommand { get; }

    public ICommand CloseCommand { get; }

    public bool IsVisible
    {
        get => _isVisible;
        private set => this.RaiseAndSetIfChanged(ref _isVisible, value);
    }

    public bool IsImagePreview
    {
        get => _isImagePreview;
        private set
        {
            this.RaiseAndSetIfChanged(ref _isImagePreview, value);
            this.RaisePropertyChanged(nameof(IsTextPreview));
        }
    }

    public bool IsTextPreview => !IsImagePreview;

    public bool IsBusy
    {
        get => _isBusy;
        private set => this.RaiseAndSetIfChanged(ref _isBusy, value);
    }

    public string FilePath
    {
        get => _filePath;
        private set => this.RaiseAndSetIfChanged(ref _filePath, value);
    }

    public string FileName
    {
        get => _fileName;
        private set => this.RaiseAndSetIfChanged(ref _fileName, value);
    }

    public string Content
    {
        get => _content;
        private set => this.RaiseAndSetIfChanged(ref _content, value);
    }

    public string StatusMessage
    {
        get => _statusMessage;
        private set => this.RaiseAndSetIfChanged(ref _statusMessage, value);
    }

    public IImage PreviewImage
    {
        get => _previewImage;
        private set
        {
            if (ReferenceEquals(_previewImage, value))
            {
                return;
            }

            if (_previewImage is IDisposable disposable)
            {
                disposable.Dispose();
            }

            this.RaiseAndSetIfChanged(ref _previewImage, value);
        }
    }

    public bool HasPreviousPage => _page?.HasPreviousPage == true;

    public bool HasNextPage => _page?.HasNextPage == true;

    public async Task RefreshAsync()
    {
        if (!IsVisible)
        {
            return;
        }

        var panel = _filesOperationsMediator.ActiveFilesPanelViewModel;
        var file = panel?.FocusedNode is { } cursor
            ? cursor as IFileViewModel
            : panel?.SelectedFileSystemNodes?.OfType<IFileViewModel>().LastOrDefault();
        if (file is null)
        {
            CancelCurrentLoad();
            ClearPreview("Select one file in the active panel.");
            return;
        }

        await LoadFileAsync(file.FullPath, file.Size);
    }

    private void OnQuickViewChanged(object sender, EventArgs eventArgs)
    {
        IsVisible = _filesOperationsMediator.IsQuickViewEnabled;
        if (!IsVisible)
        {
            CancelCurrentLoad();
            ClearPreview("Quick View is closed.");
            return;
        }

        ObserveActivePanel();
        RefreshAsync().Forget();
    }

    private void OnActiveFilesPanelChanged(object sender, EventArgs eventArgs)
    {
        ObserveActivePanel();
        if (IsVisible)
        {
            RefreshAsync().Forget();
        }
    }

    private void ObserveActivePanel()
    {
        if (_observedPanel is INotifyPropertyChanged oldNotify)
        {
            oldNotify.PropertyChanged -= OnActivePanelPropertyChanged;
        }
        if (_observedPanel is not null)
        {
            _observedPanel.CurrentDirectoryChanged -= OnActivePanelDirectoryChanged;
        }

        _observedPanel = _filesOperationsMediator.ActiveFilesPanelViewModel;
        if (_observedPanel is INotifyPropertyChanged newNotify)
        {
            newNotify.PropertyChanged += OnActivePanelPropertyChanged;
        }
        if (_observedPanel is not null)
        {
            _observedPanel.CurrentDirectoryChanged += OnActivePanelDirectoryChanged;
        }
    }

    private void OnActivePanelPropertyChanged(object sender, PropertyChangedEventArgs eventArgs)
    {
        if (!IsVisible || eventArgs.PropertyName != nameof(IFilesPanelViewModel.CanViewFile))
        {
            return;
        }

        RefreshAsync().Forget();
    }

    private void OnActivePanelDirectoryChanged(object sender, EventArgs eventArgs)
    {
        if (IsVisible)
        {
            RefreshAsync().Forget();
        }
    }

    private async Task LoadFileAsync(string filePath, long fileSize)
    {
        CancelCurrentLoad();
        _cancellation?.Dispose();
        _cancellation = new CancellationTokenSource();
        var cancellationToken = _cancellation.Token;
        var generation = Interlocked.Increment(ref _loadGeneration);

        IsBusy = true;
        FilePath = filePath;
        FileName = Path.GetFileName(filePath);
        Content = string.Empty;
        PreviewImage = null;
        IsImagePreview = false;
        _page = null;
        RaisePagingProperties();
        StatusMessage = "Loading preview...";

        try
        {
            var providerResult = await QuickViewProviderRunner.TryRunAsync(
                QuickViewProviderRegistry.GetDefaultPath(),
                filePath,
                cancellationToken);
            if (providerResult is not null)
            {
                if (generation == _loadGeneration && !cancellationToken.IsCancellationRequested)
                {
                    Content = providerResult.Content;
                    IsImagePreview = false;
                    PreviewImage = null;
                    StatusMessage = providerResult.StatusMessage;
                    RaisePagingProperties();
                }
                return;
            }

            if (TryGetArchivePreview(filePath, fileSize, cancellationToken, out var archivePreview))
            {
                var content = await archivePreview;
                if (generation == _loadGeneration && !cancellationToken.IsCancellationRequested)
                {
                    Content = content;
                    IsImagePreview = false;
                    PreviewImage = null;
                    StatusMessage = $"archive listing; {fileSize:N0} bytes";
                    RaisePagingProperties();
                }
                return;
            }

            if (OfficeDocumentQuickView.Supports(filePath))
            {
                var document = await OfficeDocumentQuickView.ReadAsync(filePath, cancellationToken);
                if (generation == _loadGeneration && !cancellationToken.IsCancellationRequested)
                {
                    Content = document.Content;
                    IsImagePreview = false;
                    PreviewImage = null;
                    StatusMessage = $"{document.Format} text preview; {fileSize:N0} bytes";
                    RaisePagingProperties();
                }
                return;
            }

            if (ImageExtensions.Contains(Path.GetExtension(filePath)))
            {
                if (fileSize > MaximumImageBytes)
                {
                    StatusMessage = $"Image preview is limited to {MaximumImageBytes / (1024 * 1024)} MiB.";
                    return;
                }

                var bitmap = await Task.Run(() => (IImage) new Bitmap(filePath), cancellationToken);
                if (generation != _loadGeneration || cancellationToken.IsCancellationRequested)
                {
                    (bitmap as IDisposable)?.Dispose();
                    return;
                }

                PreviewImage = bitmap;
                IsImagePreview = true;
                StatusMessage = $"{FileName} — {fileSize:N0} bytes";
                return;
            }

            var mode = FileViewerMode.Text;
            var page = await _fileViewerService.ReadPageAsync(
                filePath,
                0,
                PageSize,
                mode,
                cancellationToken: cancellationToken);
            if (page.IsProbablyBinary)
            {
                mode = FileViewerMode.Hex;
                page = await _fileViewerService.ReadPageAsync(
                    filePath,
                    0,
                    PageSize,
                    mode,
                    cancellationToken: cancellationToken);
            }

            if (generation == _loadGeneration && !cancellationToken.IsCancellationRequested)
            {
                ApplyPage(page, mode);
            }
        }
        catch (OperationCanceledException)
        {
            // A new selection or closing Quick View superseded this load.
        }
        catch (Exception exception)
        {
            if (generation == _loadGeneration)
            {
                Content = string.Empty;
                StatusMessage = exception.Message;
            }
        }
        finally
        {
            if (generation == _loadGeneration)
            {
                IsBusy = false;
            }
        }
    }

    private static bool TryGetArchivePreview(string filePath, long fileSize, CancellationToken cancellationToken,
        out Task<string> preview)
    {
        var extension = Path.GetExtension(filePath);
        if (!string.Equals(extension, ".zip", StringComparison.OrdinalIgnoreCase) || fileSize > 256L * 1024 * 1024)
        {
            preview = null;
            return false;
        }

        preview = Task.Run(() =>
        {
            cancellationToken.ThrowIfCancellationRequested();
            using var archive = ZipFile.OpenRead(filePath);
            var lines = archive.Entries
                .Select(entry => $"{entry.FullName}\t{entry.Length:N0} bytes")
                .ToArray();
            return lines.Length == 0 ? "(empty archive)" : string.Join(Environment.NewLine, lines);
        }, cancellationToken);
        return true;
    }

    private async Task PreviousPageAsync()
    {
        if (_page?.HasPreviousPage != true)
        {
            return;
        }

        await LoadPageAsync(Math.Max(0, _page.Offset - PageSize), _mode);
    }

    private async Task NextPageAsync()
    {
        if (_page?.HasNextPage != true)
        {
            return;
        }

        await LoadPageAsync(_page.Offset + _page.BytesRead, _mode);
    }

    private async Task LoadPageAsync(long offset, FileViewerMode mode)
    {
        if (string.IsNullOrWhiteSpace(FilePath))
        {
            return;
        }

        CancelCurrentLoad();
        _cancellation?.Dispose();
        _cancellation = new CancellationTokenSource();
        var cancellationToken = _cancellation.Token;
        var generation = Interlocked.Increment(ref _loadGeneration);
        IsBusy = true;
        try
        {
            var page = await _fileViewerService.ReadPageAsync(
                FilePath,
                offset,
                PageSize,
                mode,
                cancellationToken: cancellationToken);
            if (generation == _loadGeneration && !cancellationToken.IsCancellationRequested)
            {
                ApplyPage(page, mode);
            }
        }
        catch (OperationCanceledException)
        {
            // A later navigation or selection superseded this page.
        }
        catch (Exception exception)
        {
            if (generation == _loadGeneration)
            {
                StatusMessage = exception.Message;
            }
        }
        finally
        {
            if (generation == _loadGeneration)
            {
                IsBusy = false;
            }
        }
    }

    private void ApplyPage(FileViewerPage page, FileViewerMode mode)
    {
        _page = page;
        _mode = mode;
        Content = page.Content ?? string.Empty;
        IsImagePreview = false;
        PreviewImage = null;
        var lastByte = page.BytesRead == 0 ? page.Offset : page.Offset + page.BytesRead - 1;
        StatusMessage = $"{mode.ToString().ToLowerInvariant()}; " +
                        $"bytes {page.Offset:N0}-{lastByte:N0} of {page.FileLength:N0}; " +
                        $"encoding {page.EncodingName}.";
        RaisePagingProperties();
    }

    private void RaisePagingProperties()
    {
        this.RaisePropertyChanged(nameof(HasPreviousPage));
        this.RaisePropertyChanged(nameof(HasNextPage));
    }

    private void Close()
    {
        if (_filesOperationsMediator.IsQuickViewEnabled)
        {
            _filesOperationsMediator.ToggleQuickView();
        }
    }

    private void CancelCurrentLoad()
    {
        Interlocked.Increment(ref _loadGeneration);
        _cancellation?.Cancel();
    }

    private void ClearPreview(string statusMessage)
    {
        _page = null;
        _mode = FileViewerMode.Text;
        FilePath = string.Empty;
        FileName = string.Empty;
        Content = string.Empty;
        PreviewImage = null;
        IsImagePreview = false;
        IsBusy = false;
        StatusMessage = statusMessage;
        RaisePagingProperties();
    }

    public void Dispose()
    {
        _filesOperationsMediator.ActiveFilesPanelChanged -= OnActiveFilesPanelChanged;
        _filesOperationsMediator.QuickViewChanged -= OnQuickViewChanged;
        if (_observedPanel is INotifyPropertyChanged notify)
        {
            notify.PropertyChanged -= OnActivePanelPropertyChanged;
        }
        if (_observedPanel is not null)
        {
            _observedPanel.CurrentDirectoryChanged -= OnActivePanelDirectoryChanged;
        }

        CancelCurrentLoad();
        _cancellation?.Dispose();
        PreviewImage = null;
    }
}
