using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using RikerCommander.Services.Abstractions;
using RikerCommander.Services.Abstractions.Behaviors;
using RikerCommander.Services.Abstractions.Models.Enums;
using RikerCommander.ViewModels.Interfaces.Behaviors;
using RikerCommander.ViewModels.Interfaces.MainWindow.FilePanels.Nodes;
using RikerCommander.ViewModels.Services.Interfaces;
using ReactiveUI.Reactive;

namespace RikerCommander.ViewModels.Implementations.MainWindow.FilePanels.Nodes;

public class FileViewModel : FileSystemNodeViewModelBase, IFileViewModel
{
    private readonly IFileSizeFormatter _fileSizeFormatter;
    private readonly IFileTypeMapper _fileTypeMapper;
    private readonly IShellIconsCacheService _shellIconsCacheService;
    private readonly IconsType _iconsType;
    
    private long _size;
    private IImage _shellIcon;
    private IImage _thumbnail;
    private CancellationTokenSource _thumbnailCancellation;
    private bool? _useShellIcon;

    // Helper to load icon only on demand.
    // (Reason: Can't use icon member itself, since null is valid value,
    // in case file has no shell icon)
    private bool _loadedShellIcon;
    
    public string Extension { get; set; }

    public long Size
    {
        get => _size;
        set
        {
            this.RaiseAndSetIfChanged(ref _size, value);
            this.RaisePropertyChanged(nameof(FormattedSize));
        }
    }

    public string FormattedSize => _fileSizeFormatter.GetFormattedSize(Size);

    /// <summary>
    /// A lazily prepared image preview used by the thumbnail panel mode.  It is
    /// deliberately not loaded from the property getter so normal list modes do
    /// not decode every image in a directory.
    /// </summary>
    public IImage Thumbnail => _thumbnail;

    public bool HasThumbnail => _thumbnail is not null;

    public FileContentType Type => _fileTypeMapper.GetFileType(Extension);

    public FileViewModel(
        IFileSystemNodeOpeningBehavior fileSystemNodeOpeningBehavior,
        IFileSystemNodePropertiesBehavior fileSystemNodePropertiesBehavior,
        IFileSystemNodeFacade fileSystemNodeFacade,
        bool shouldShowOpenSubmenu,
        IFileSizeFormatter fileSizeFormatter,
        IFileTypeMapper fileTypeMapper,
        IShellIconsCacheService shellIconsCacheService,
        IconsType iconsType)
        : base(
            fileSystemNodeOpeningBehavior,
            fileSystemNodePropertiesBehavior,
            fileSystemNodeFacade,
            shouldShowOpenSubmenu)
    {
        _fileSizeFormatter = fileSizeFormatter;
        _fileTypeMapper = fileTypeMapper;
        _shellIconsCacheService = shellIconsCacheService;
        _iconsType = iconsType;
    }

    public IImage ShellIcon
    {
        get
        {
            TryLoadIcon();
            
            return _shellIcon;
        }
    }

    public bool UseShellIcons
    {
        get
        {
            _useShellIcon ??= ComputeUseShellIcons();
            
            return (bool)_useShellIcon;
        }
    }
    
    private bool ComputeUseShellIcons()
    {
        if (_iconsType == IconsType.Builtin)
            return false;

        // still need to some check, before can return true
        // if not first time, and already have value
        TryLoadIcon();

        // file has no shell icon, so fallback to use builtin icons
        return _shellIcon != null;
    }

    private void TryLoadIcon()
    {
        if (_loadedShellIcon)
        {
            return;
        }
        
        _shellIcon = _shellIconsCacheService.GetIcon(FullPath).Bitmap;
        _loadedShellIcon = true;
    }

    public void LoadThumbnail()
    {
        if (_thumbnail is not null || !File.Exists(FullPath))
        {
            return;
        }

        if (Type == FileContentType.Image)
        {
            if (Size > 50L * 1024 * 1024)
            {
                return;
            }

            try
            {
                _thumbnail = new Bitmap(FullPath);
                this.RaisePropertyChanged(nameof(Thumbnail));
                this.RaisePropertyChanged(nameof(HasThumbnail));
            }
            catch
            {
                // A damaged or unsupported image must never prevent directory listing.
                _thumbnail = null;
            }
            return;
        }

        if (_thumbnailCancellation is {IsCancellationRequested: false})
        {
            return;
        }

        _thumbnailCancellation = new CancellationTokenSource();
        _ = LoadProviderThumbnailAsync(_thumbnailCancellation);
    }

    private async Task LoadProviderThumbnailAsync(CancellationTokenSource cancellation)
    {
        try
        {
            byte[] bytes;
            if (!ThumbnailMemoryCache.Shared.TryGet(FullPath, out bytes))
            {
                var result = await ThumbnailProviderRunner.TryRunAsync(
                    QuickViewProviderRegistry.GetDefaultPath(), FullPath, cancellation.Token);
                bytes = result?.ImageBytes;
                if (bytes is null || bytes.Length == 0)
                {
                    return;
                }
                ThumbnailMemoryCache.Shared.Add(FullPath, bytes);
            }

            cancellation.Token.ThrowIfCancellationRequested();
            using var stream = new MemoryStream(bytes, writable: false);
            var thumbnail = new Bitmap(stream);
            if (cancellation.IsCancellationRequested)
            {
                thumbnail.Dispose();
                return;
            }

            _thumbnail = thumbnail;
            this.RaisePropertyChanged(nameof(Thumbnail));
            this.RaisePropertyChanged(nameof(HasThumbnail));
        }
        catch (OperationCanceledException)
        {
            // Leaving thumbnail mode or changing directory cancels stale providers.
        }
        catch
        {
            // Provider failures, stale files and invalid image output fall back to the normal icon.
        }
        finally
        {
            if (ReferenceEquals(_thumbnailCancellation, cancellation))
            {
                cancellation.Dispose();
                _thumbnailCancellation = null;
            }
        }
    }

    public void ClearThumbnail()
    {
        _thumbnailCancellation?.Cancel();
        _thumbnailCancellation?.Dispose();
        _thumbnailCancellation = null;

        if (_thumbnail is null)
        {
            return;
        }

        if (_thumbnail is IDisposable disposable)
        {
            disposable.Dispose();
        }
        _thumbnail = null;
        this.RaisePropertyChanged(nameof(Thumbnail));
        this.RaisePropertyChanged(nameof(HasThumbnail));
    }
}