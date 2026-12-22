using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Input;
using RikerCommander.Services.Abstractions;
using RikerCommander.Services.Abstractions.Models.Viewer;
using RikerCommander.ViewModels.Implementations.Dialogs.NavigationParameters;
using RikerCommander.ViewModels.Services;
using ReactiveUI.Reactive;

namespace RikerCommander.ViewModels.Implementations.Dialogs;

public sealed class FileViewerDialogViewModel :
    ParameterizedDialogViewModelBaseAsync<DialogResultBase, FileViewerNavigationParameter>, IDisposable
{
    private const int PageSize = 64 * 1024;
    private readonly IFileViewerService _fileViewerService;
    private CancellationTokenSource _cancellation;
    private FileViewerPage _page;
    private string _filePath = string.Empty;
    private string _content = string.Empty;
    private string _selectedEncoding = "Auto";
    private FileViewerMode _selectedMode;
    private string _searchText = string.Empty;
    private string _statusMessage = string.Empty;
    private bool _matchCase;
    private bool _isBusy;
    private int _selectionStart;
    private int _selectionEnd;
    private IReadOnlyList<string> _filePaths = Array.Empty<string>();
    private int _fileIndex;
    private long _nextSearchOffset;
    private string _lastSearchText = string.Empty;
    private bool _lastSearchMatchCase;

    public FileViewerDialogViewModel(IFileViewerService fileViewerService)
    {
        _fileViewerService = fileViewerService;
        Modes = new[] {FileViewerMode.Text, FileViewerMode.Hex};
        Encodings = new[]
        {
            "Auto", "utf-8", "utf-16", "utf-16BE", "utf-32", "us-ascii", "iso-8859-1",
            "windows-874", "windows-1250", "windows-1251", "windows-1252", "windows-1253",
            "windows-1254", "windows-1255", "windows-1256", "windows-1257", "windows-1258",
            "ibm437", "ibm737", "ibm775", "ibm850", "ibm852", "ibm855", "ibm857", "ibm858",
            "ibm860", "ibm861", "ibm863", "ibm865", "ibm866", "ibm869", "iso-8859-2",
            "iso-8859-3", "iso-8859-4", "iso-8859-5", "iso-8859-6", "iso-8859-7", "iso-8859-8",
            "iso-8859-9", "iso-8859-13", "iso-8859-15", "koi8-r", "koi8-u", "shift_jis", "euc-jp", "gb2312", "big5", "euc-kr"
        };
        PreviousPageCommand = ReactiveCommand.CreateFromTask(PreviousPageAsync);
        NextPageCommand = ReactiveCommand.CreateFromTask(NextPageAsync);
        PreviousFileCommand = ReactiveCommand.CreateFromTask(() => LoadFileAsync(_fileIndex - 1));
        NextFileCommand = ReactiveCommand.CreateFromTask(() => LoadFileAsync(_fileIndex + 1));
        ReloadCommand = ReactiveCommand.CreateFromTask(() => LoadPageAsync(_page?.Offset ?? 0));
        FindNextCommand = ReactiveCommand.CreateFromTask(FindNextAsync);
        CancelCommand = ReactiveCommand.Create(Cancel);
    }

    public IReadOnlyList<FileViewerMode> Modes { get; }

    public IReadOnlyList<string> Encodings { get; }

    public ICommand PreviousPageCommand { get; }

    public ICommand NextPageCommand { get; }

    public ICommand PreviousFileCommand { get; }

    public ICommand NextFileCommand { get; }

    public ICommand ReloadCommand { get; }

    public ICommand FindNextCommand { get; }

    public ICommand CancelCommand { get; }

    public string FilePath
    {
        get => _filePath;
        private set => this.RaiseAndSetIfChanged(ref _filePath, value);
    }

    public string FileName => Path.GetFileName(FilePath);

    public int FileIndex
    {
        get => _fileIndex;
        private set
        {
            if (_fileIndex == value)
            {
                return;
            }

            this.RaiseAndSetIfChanged(ref _fileIndex, value);
            this.RaisePropertyChanged(nameof(CanNavigatePreviousFile));
            this.RaisePropertyChanged(nameof(CanNavigateNextFile));
        }
    }

    public bool CanNavigatePreviousFile => FileIndex > 0;

    public bool CanNavigateNextFile => FileIndex + 1 < _filePaths.Count;

    public string Content
    {
        get => _content;
        private set => this.RaiseAndSetIfChanged(ref _content, value);
    }

    public string SelectedEncoding
    {
        get => _selectedEncoding;
        set => this.RaiseAndSetIfChanged(ref _selectedEncoding, value);
    }

    public FileViewerMode SelectedMode
    {
        get => _selectedMode;
        set => this.RaiseAndSetIfChanged(ref _selectedMode, value);
    }

    public string SearchText
    {
        get => _searchText;
        set
        {
            this.RaiseAndSetIfChanged(ref _searchText, value);
            ResetSearch();
        }
    }

    public bool MatchCase
    {
        get => _matchCase;
        set
        {
            this.RaiseAndSetIfChanged(ref _matchCase, value);
            ResetSearch();
        }
    }

    public string StatusMessage
    {
        get => _statusMessage;
        private set => this.RaiseAndSetIfChanged(ref _statusMessage, value);
    }

    public bool IsBusy
    {
        get => _isBusy;
        private set => this.RaiseAndSetIfChanged(ref _isBusy, value);
    }

    public int SelectionStart
    {
        get => _selectionStart;
        private set => this.RaiseAndSetIfChanged(ref _selectionStart, value);
    }

    public int SelectionEnd
    {
        get => _selectionEnd;
        private set => this.RaiseAndSetIfChanged(ref _selectionEnd, value);
    }

    public override async Task ActivateAsync(
        FileViewerNavigationParameter parameter,
        CancellationToken cancellationToken = default)
    {
        if (parameter is null || string.IsNullOrWhiteSpace(parameter.FilePath))
        {
            throw new ArgumentException("A file must be selected for viewing.", nameof(parameter));
        }

        _filePaths = parameter.FilePaths;
        FileIndex = parameter.InitialIndex;
        SetFilePath(parameter.FilePath);
        await LoadPageAsync(0, cancellationToken);
    }

    private async Task LoadFileAsync(int index)
    {
        if (index < 0 || index >= _filePaths.Count || index == FileIndex)
        {
            return;
        }

        FileIndex = index;
        SetFilePath(_filePaths[index]);
        await LoadPageAsync(0);
    }

    private void SetFilePath(string path)
    {
        FilePath = path;
        this.RaisePropertyChanged(nameof(FileName));
    }

    private Task PreviousPageAsync()
    {
        if (_page is null || !_page.HasPreviousPage)
        {
            return Task.CompletedTask;
        }

        return LoadPageAsync(Math.Max(0, _page.Offset - PageSize));
    }

    private Task NextPageAsync()
    {
        if (_page is null || !_page.HasNextPage)
        {
            return Task.CompletedTask;
        }

        return LoadPageAsync(_page.Offset + _page.BytesRead);
    }

    private async Task LoadPageAsync(long offset, CancellationToken externalCancellation = default)
    {
        Cancel();
        _cancellation?.Dispose();
        _cancellation = CancellationTokenSource.CreateLinkedTokenSource(externalCancellation);
        IsBusy = true;
        try
        {
            _page = await _fileViewerService.ReadPageAsync(
                FilePath,
                offset,
                PageSize,
                SelectedMode,
                SelectedEncoding == "Auto" ? null : SelectedEncoding,
                _cancellation.Token);
            ApplyPage(_page, true);
        }
        catch (OperationCanceledException) when (!externalCancellation.IsCancellationRequested)
        {
            StatusMessage = "Loading cancelled.";
        }
        catch (Exception exception)
        {
            Content = string.Empty;
            StatusMessage = exception.Message;
        }
        finally
        {
            IsBusy = false;
        }
    }

    private async Task FindNextAsync()
    {
        if (string.IsNullOrEmpty(SearchText))
        {
            StatusMessage = "Enter text to find in the file.";
            return;
        }

        if (SelectedMode != FileViewerMode.Text)
        {
            StatusMessage = "Full-file search is available in Text mode.";
            return;
        }

        if (!string.Equals(_lastSearchText, SearchText, StringComparison.Ordinal) ||
            _lastSearchMatchCase != MatchCase)
        {
            _nextSearchOffset = _page?.Offset ?? 0;
            _lastSearchText = SearchText;
            _lastSearchMatchCase = MatchCase;
        }

        Cancel();
        _cancellation?.Dispose();
        _cancellation = new CancellationTokenSource();
        IsBusy = true;
        try
        {
            var hit = await _fileViewerService.FindNextAsync(
                FilePath,
                SearchText,
                _nextSearchOffset,
                PageSize,
                MatchCase,
                SelectedEncoding == "Auto" ? null : SelectedEncoding,
                true,
                _cancellation.Token);
            if (hit is null)
            {
                StatusMessage = "No matches in the file.";
                return;
            }

            _page = hit.Page;
            ApplyPage(_page, false);
            SelectionStart = hit.CharacterOffset;
            SelectionEnd = hit.CharacterOffset + hit.CharacterLength;
            _nextSearchOffset = hit.ByteOffset + Math.Max(hit.ByteLength, 1);
            StatusMessage = hit.Wrapped
                ? $"Search wrapped to byte {hit.ByteOffset:N0}."
                : $"Match at byte {hit.ByteOffset:N0} of {_page.FileLength:N0}.";
        }
        catch (OperationCanceledException)
        {
            StatusMessage = "Search cancelled.";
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

    private void ResetSearch()
    {
        _nextSearchOffset = _page?.Offset ?? 0;
        _lastSearchText = string.Empty;
        SelectionStart = 0;
        SelectionEnd = 0;
    }

    private void ApplyPage(FileViewerPage page, bool resetSearch)
    {
        Content = page.Content;
        if (resetSearch)
        {
            ResetSearch();
        }

        var lastByte = page.BytesRead == 0 ? page.Offset : page.Offset + page.BytesRead - 1;
        var binaryWarning = page.IsProbablyBinary && SelectedMode == FileViewerMode.Text
            ? " Binary data detected; Hex mode is recommended."
            : string.Empty;
        StatusMessage = $"Bytes {page.Offset:N0}-{lastByte:N0} of {page.FileLength:N0}; " +
                        $"encoding {page.EncodingName}.{binaryWarning}";
    }

    private void Cancel() => _cancellation?.Cancel();

    public void Dispose()
    {
        Cancel();
        _cancellation?.Dispose();
    }
}
