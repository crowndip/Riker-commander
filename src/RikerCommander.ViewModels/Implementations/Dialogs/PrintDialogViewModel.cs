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
    private PrintSourceKind _sourceKind;
    private bool _recursive;
    private string _directoryDocument;

    public ObservableCollection<NativePrinter> Printers { get; } = new();
    public System.Collections.Generic.IReadOnlyList<string> PageSizes => NativePrintService.PageSizes;

    [Reactive] private NativePrinter _selectedPrinter;
    [Reactive] private int _copies = 1;
    [Reactive] private string _selectedPageSize = "A4";
    [Reactive] private bool _landscape;
    [Reactive] private string _sourceDescription;
    [Reactive] private string _previewText;
    [Reactive] private string _statusMessage;
    [Reactive] private bool _isBusy;

    public string PlatformLayoutNote => OperatingSystem.IsWindows()
        ? "Windows uses the selected printer driver's configured paper and orientation for native file printing."
        : "Paper size, orientation and copies are submitted to the CUPS print queue.";

    public ICommand RefreshPrintersCommand { get; }
    public ICommand PrintCommand { get; }

    public PrintDialogViewModel()
    {
        RefreshPrintersCommand = ReactiveCommand.CreateFromTask(LoadPrintersAsync);
        PrintCommand = ReactiveCommand.CreateFromTask(PrintAsync);
    }

    public override async Task ActivateAsync(
        PrintNavigationParameter parameter, CancellationToken cancellationToken = default)
    {
        _sourcePath = parameter.SourcePath;
        _sourceKind = parameter.SourceKind;
        _recursive = parameter.Recursive;
        SourceDescription = _sourceKind == PrintSourceKind.DirectoryListing
            ? $"Directory listing: {_sourcePath}" + (_recursive ? " (including subdirectories)" : string.Empty)
            : $"File: {_sourcePath}";
        PreparePreview();
        await LoadPrintersAsync(cancellationToken);
    }

    private void PreparePreview()
    {
        try
        {
            if (_sourceKind == PrintSourceKind.DirectoryListing)
            {
                _directoryDocument = DirectoryPrintDocument.Build(_sourcePath, _recursive);
                PreviewText = TruncatePreview(_directoryDocument);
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
                _directoryDocument ??= DirectoryPrintDocument.Build(_sourcePath, _recursive);
                temporaryPath = Path.Combine(Path.GetTempPath(), $"rikercommander-directory-{Guid.NewGuid():N}.txt");
                await File.WriteAllTextAsync(temporaryPath, _directoryDocument, new UTF8Encoding(false));
                source = temporaryPath;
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
