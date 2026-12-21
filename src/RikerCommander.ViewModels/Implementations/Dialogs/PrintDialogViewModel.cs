using System;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Input;
using RikerCommander.ViewModels.Implementations.Dialogs.NavigationParameters;
using RikerCommander.ViewModels.Services;
using ReactiveUI.Reactive;
using ReactiveUI.SourceGenerators;

namespace RikerCommander.ViewModels.Implementations.Dialogs;

/// <summary>
/// Native print-queue chooser shared by file-content and directory-listing commands.
/// It deliberately submits through argument lists rather than a command shell.
/// </summary>
public sealed partial class PrintDialogViewModel :
    ParameterizedDialogViewModelBaseAsync<DialogResultBase, PrintNavigationParameter>
{
    private string _sourcePath;
    private System.Collections.Generic.IReadOnlyList<string> _sourcePaths = Array.Empty<string>();
    private PrintSourceKind _sourceKind;
    private bool _recursive;
    private string _directoryDocument;

    public ObservableCollection<NativePrinter> Printers { get; } = new();
    public System.Collections.Generic.IReadOnlyList<string> PageSizes => NativePrintService.PageSizes;
    public System.Collections.Generic.IReadOnlyList<int> EntryLimits { get; } = new[] {10000, 50000, 100000};
    public System.Collections.Generic.IReadOnlyList<int> DepthLimits { get; } = new[] {0, 1, 2, 5, 10, 100};
    public int SelectedDepthLimit
    {
        get => _selectedDepthLimit;
        set { this.RaiseAndSetIfChanged(ref _selectedDepthLimit, value); RefreshDirectoryPreview(); }
    }
    public string MinimumFileSizeText
    {
        get => _minimumFileSizeText;
        set { this.RaiseAndSetIfChanged(ref _minimumFileSizeText, value); RefreshDirectoryPreview(); }
    }
    public string MaximumFileSizeText
    {
        get => _maximumFileSizeText;
        set { this.RaiseAndSetIfChanged(ref _maximumFileSizeText, value); RefreshDirectoryPreview(); }
    }
    public bool IncludeDirectoryHeadings
    {
        get => _includeDirectoryHeadings;
        set { this.RaiseAndSetIfChanged(ref _includeDirectoryHeadings, value); RefreshDirectoryPreview(); }
    }
    public bool IncludeSummary
    {
        get => _includeSummary;
        set { this.RaiseAndSetIfChanged(ref _includeSummary, value); RefreshDirectoryPreview(); }
    }
    public int SelectedEntryLimit
    {
        get => _selectedEntryLimit;
        set { this.RaiseAndSetIfChanged(ref _selectedEntryLimit, value); RefreshDirectoryPreview(); }
    }
    public System.Collections.Generic.IReadOnlyList<DirectoryPrintDateFormat> DateFormats =>
        Enum.GetValues<DirectoryPrintDateFormat>();
    public System.Collections.Generic.IReadOnlyList<DirectoryPrintOutputFormat> OutputFormats =>
        Enum.GetValues<DirectoryPrintOutputFormat>();
    public DirectoryPrintOutputFormat SelectedOutputFormat
    {
        get => _selectedOutputFormat;
        set { this.RaiseAndSetIfChanged(ref _selectedOutputFormat, value); RefreshDirectoryPreview(); }
    }
    public DirectoryPrintDateFormat SelectedDateFormat
    {
        get => _selectedDateFormat;
        set { this.RaiseAndSetIfChanged(ref _selectedDateFormat, value); RefreshDirectoryPreview(); }
    }
    public System.Collections.Generic.IReadOnlyList<DirectoryPrintSortOrder> SortOrders =>
        Enum.GetValues<DirectoryPrintSortOrder>();
    public DirectoryPrintSortOrder SelectedSortOrder
    {
        get => _selectedSortOrder;
        set { this.RaiseAndSetIfChanged(ref _selectedSortOrder, value); RefreshDirectoryPreview(); }
    }
    public bool SortDescending
    {
        get => _sortDescending;
        set { this.RaiseAndSetIfChanged(ref _sortDescending, value); RefreshDirectoryPreview(); }
    }
    public bool CaseSensitiveSort
    {
        get => _caseSensitiveSort;
        set { this.RaiseAndSetIfChanged(ref _caseSensitiveSort, value); RefreshDirectoryPreview(); }
    }
    public bool DirectoriesFirst
    {
        get => _directoriesFirst;
        set { this.RaiseAndSetIfChanged(ref _directoriesFirst, value); RefreshDirectoryPreview(); }
    }
    public bool ShowFullPaths
    {
        get => _showFullPaths;
        set { this.RaiseAndSetIfChanged(ref _showFullPaths, value); RefreshDirectoryPreview(); }
    }
    public bool IncludeAttributes
    {
        get => _includeAttributes;
        set { this.RaiseAndSetIfChanged(ref _includeAttributes, value); RefreshDirectoryPreview(); }
    }
    public bool SeparateExtension
    {
        get => _separateExtension;
        set { this.RaiseAndSetIfChanged(ref _separateExtension, value); RefreshDirectoryPreview(); }
    }
    public bool IncludeCreated
    {
        get => _includeCreated;
        set { this.RaiseAndSetIfChanged(ref _includeCreated, value); RefreshDirectoryPreview(); }
    }
    public bool IncludeAccessed
    {
        get => _includeAccessed;
        set { this.RaiseAndSetIfChanged(ref _includeAccessed, value); RefreshDirectoryPreview(); }
    }
    public bool HumanReadableSizes
    {
        get => _humanReadableSizes;
        set { this.RaiseAndSetIfChanged(ref _humanReadableSizes, value); RefreshDirectoryPreview(); }
    }
    public string NameMask
    {
        get => _nameMask;
        set { this.RaiseAndSetIfChanged(ref _nameMask, value); RefreshDirectoryPreview(); }
    }
    public bool IncludeFiles
    {
        get => _includeFiles;
        set { this.RaiseAndSetIfChanged(ref _includeFiles, value); RefreshDirectoryPreview(); }
    }
    public bool IncludeDirectories
    {
        get => _includeDirectories;
        set { this.RaiseAndSetIfChanged(ref _includeDirectories, value); RefreshDirectoryPreview(); }
    }
    public bool IncludeHidden
    {
        get => _includeHidden;
        set { this.RaiseAndSetIfChanged(ref _includeHidden, value); RefreshDirectoryPreview(); }
    }
    public bool IncludeSystem
    {
        get => _includeSystem;
        set { this.RaiseAndSetIfChanged(ref _includeSystem, value); RefreshDirectoryPreview(); }
    }
    public bool IncludeModified
    {
        get => _includeModified;
        set { this.RaiseAndSetIfChanged(ref _includeModified, value); RefreshDirectoryPreview(); }
    }
    public bool IncludeSize
    {
        get => _includeSize;
        set { this.RaiseAndSetIfChanged(ref _includeSize, value); RefreshDirectoryPreview(); }
    }

    [Reactive] private NativePrinter _selectedPrinter;
    [Reactive] private int _copies = 1;
    [Reactive] private string _selectedPageSize = "A4";
    [Reactive] private bool _landscape;
    [Reactive] private bool _isDirectoryListing;
    private string _nameMask = "*.*";
    private bool _includeFiles = true;
    private bool _includeDirectories = true;
    private bool _includeHidden = true;
    private bool _includeSystem = true;
    private bool _includeModified = true;
    private bool _includeSize = true;
    private DirectoryPrintSortOrder _selectedSortOrder;
    private DirectoryPrintDateFormat _selectedDateFormat;
    private DirectoryPrintOutputFormat _selectedOutputFormat;
    private int _selectedEntryLimit = 100000;
    private int _selectedDepthLimit = 100;
    private string _minimumFileSizeText = "0";
    private string _maximumFileSizeText = string.Empty;
    private bool _includeDirectoryHeadings;
    private bool _includeSummary;
    private bool _sortDescending;
    private bool _caseSensitiveSort;
    private bool _directoriesFirst = true;
    private bool _showFullPaths;
    private bool _includeAttributes;
    private bool _separateExtension;
    private bool _includeCreated;
    private bool _includeAccessed;
    private bool _humanReadableSizes;
    [Reactive] private string _sourceDescription;
    [Reactive] private string _previewText;
    [Reactive] private string _statusMessage;
    [Reactive] private bool _isBusy;

    public string PlatformLayoutNote => OperatingSystem.IsWindows()
        ? "Windows uses the selected printer driver's configured paper and orientation for native file printing."
        : "Paper size, orientation and copies are submitted to the CUPS print queue.";

    public ICommand RefreshPrintersCommand { get; }
    public ICommand RefreshPreviewCommand { get; }
    public ICommand PrintCommand { get; }

    public PrintDialogViewModel()
    {
        RefreshPrintersCommand = ReactiveCommand.CreateFromTask(LoadPrintersAsync);
        RefreshPreviewCommand = ReactiveCommand.Create(PreparePreview);
        PrintCommand = ReactiveCommand.CreateFromTask(PrintAsync);
    }

    public override async Task ActivateAsync(
        PrintNavigationParameter parameter, CancellationToken cancellationToken = default)
    {
        _sourcePath = parameter.SourcePath;
        _sourcePaths = parameter.SourcePaths;
        _sourceKind = parameter.SourceKind;
        _recursive = parameter.Recursive;
        IsDirectoryListing = _sourceKind == PrintSourceKind.DirectoryListing;
        SourceDescription = _sourceKind == PrintSourceKind.DirectoryListing
            ? $"Directory listing: {_sourcePath}" + (_recursive ? " (including subdirectories)" : string.Empty)
            : _sourcePaths.Count > 1 ? $"Files: {_sourcePaths.Count} selected" : $"File: {_sourcePath}";
        PreparePreview();
        await LoadPrintersAsync(cancellationToken);
    }

    private void PreparePreview()
    {
        try
        {
            if (_sourceKind == PrintSourceKind.DirectoryListing)
            {
                _directoryDocument = DirectoryPrintDocument.Build(
                    _sourcePath, _recursive, options: GetDirectoryPrintOptions());
                PreviewText = TruncatePreview(_directoryDocument);
                return;
            }

            if (_sourcePaths.Count > 1)
            {
                PreviewText = string.Join(Environment.NewLine, _sourcePaths.Select(path =>
                {
                    var info = new FileInfo(path);
                    return info.Exists ? $"{info.Name}\t{info.Length:N0} bytes" : $"{path}\tMissing";
                }));
                return;
            }

            var info = new FileInfo(_sourcePath);
            if (!info.Exists)
            {
                PreviewText = "The selected file no longer exists.";
            }
            else if (info.Length <= 1024 * 1024 && IsTextFile(info.Extension))
            {
                PreviewText = TruncatePreview(File.ReadAllText(info.FullName));
            }
            else
            {
                PreviewText = $"{info.Name}\n{info.Length:N0} bytes\n\n" +
                              "This file will be printed by its registered native application.";
            }
        }
        catch (Exception exception)
        {
            PreviewText = $"Unable to prepare the print preview: {exception.Message}";
        }
    }

    private DirectoryPrintOptions GetDirectoryPrintOptions() => new(
        IncludeFiles, IncludeDirectories, IncludeHidden, IncludeModified, IncludeSize,
        SelectedSortOrder, SortDescending, DirectoriesFirst, ShowFullPaths, IncludeAttributes, NameMask,
        SeparateExtension, IncludeCreated, IncludeAccessed, HumanReadableSizes, SelectedDateFormat, IncludeSystem,
        SelectedEntryLimit, CaseSensitiveSort, SelectedDepthLimit, IncludeDirectoryHeadings, IncludeSummary,
        ParseSizeBound(MinimumFileSizeText, "minimum"), ParseOptionalSizeBound(MaximumFileSizeText), SelectedOutputFormat);

    private static long ParseSizeBound(string text, string label)
    {
        if (!long.TryParse(text, out var value) || value < 0)
        {
            throw new FormatException($"The {label} file size must be a non-negative number of bytes.");
        }

        return value;
    }

    private static long? ParseOptionalSizeBound(string text) =>
        string.IsNullOrWhiteSpace(text) ? null : ParseSizeBound(text, "maximum");

    private void RefreshDirectoryPreview()
    {
        if (IsDirectoryListing)
        {
            PreparePreview();
        }
    }

    private async Task LoadPrintersAsync(CancellationToken cancellationToken = default)
    {
        IsBusy = true;
        StatusMessage = "Discovering native print queues…";
        try
        {
            var selectedName = SelectedPrinter?.Name;
            var discovered = await NativePrintService.DiscoverPrintersAsync(cancellationToken);
            Printers.Clear();
            foreach (var printer in discovered)
            {
                Printers.Add(printer);
            }
            SelectedPrinter = Printers.FirstOrDefault(printer =>
                                  string.Equals(printer.Name, selectedName, StringComparison.OrdinalIgnoreCase))
                              ?? Printers.FirstOrDefault(printer => printer.IsDefault)
                              ?? Printers.FirstOrDefault();
            StatusMessage = Printers.Count == 0
                ? "No native print queues were discovered. Configure a printer and refresh the list."
                : $"Discovered {Printers.Count} print queue(s).";
        }
        catch (OperationCanceledException)
        {
            StatusMessage = "Printer discovery was cancelled.";
        }
        finally
        {
            IsBusy = false;
        }
    }

    private async Task PrintAsync()
    {
        if (SelectedPrinter is null)
        {
            StatusMessage = "Select an available printer before printing.";
            return;
        }

        string temporaryPath = null;
        IsBusy = true;
        StatusMessage = "Submitting the print job…";
        try
        {
            var source = _sourcePath;
            if (_sourceKind == PrintSourceKind.DirectoryListing)
            {
                _directoryDocument = DirectoryPrintDocument.Build(
                    _sourcePath, _recursive, options: GetDirectoryPrintOptions());
                temporaryPath = Path.Combine(Path.GetTempPath(), $"rikercommander-directory-{Guid.NewGuid():N}.txt");
                await File.WriteAllTextAsync(temporaryPath, _directoryDocument, new UTF8Encoding(false));
                source = temporaryPath;
            }

            if (_sourceKind == PrintSourceKind.File && _sourcePaths.Count > 1)
            {
                var outcomes = new System.Collections.Generic.List<string>();
                foreach (var file in _sourcePaths)
                {
                    var fileResult = await NativePrintService.PrintAsync(
                        file, SelectedPrinter, Copies, SelectedPageSize, Landscape);
                    outcomes.Add($"{Path.GetFileName(file)}: {fileResult.Message}");
                }

                StatusMessage = string.Join(Environment.NewLine, outcomes);
                return;
            }

            var result = await NativePrintService.PrintAsync(
                source, SelectedPrinter, Copies, SelectedPageSize, Landscape);
            StatusMessage = result.Message;
        }
        catch (Exception exception)
        {
            StatusMessage = $"Unable to submit the print job: {exception.Message}";
        }
        finally
        {
            if (temporaryPath is not null)
            {
                try
                {
                    File.Delete(temporaryPath);
                }
                catch
                {
                    // The native spooler may still hold the file briefly; the OS temp cleanup remains a safe fallback.
                }
            }
            IsBusy = false;
        }
    }

    private static bool IsTextFile(string extension) => extension.ToLowerInvariant() is
        ".txt" or ".log" or ".csv" or ".tsv" or ".md" or ".json" or ".xml" or ".yaml" or ".yml" or
        ".cs" or ".fs" or ".vb" or ".cpp" or ".c" or ".h" or ".js" or ".ts" or ".css" or ".html";

    private static string TruncatePreview(string text)
    {
        const int maximumCharacters = 30000;
        if (string.IsNullOrEmpty(text) || text.Length <= maximumCharacters)
        {
            return text ?? string.Empty;
        }
        return text[..maximumCharacters] + "\n\n— Preview truncated; the complete document will be printed. —";
    }
}
