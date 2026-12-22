using System;
using System.Collections.Generic;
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

namespace RikerCommander.ViewModels.Implementations.Dialogs;

/// <summary>
/// A bounded, editable, side-by-side text comparison. Both files share the same
/// aligned row model, so selection and vertical navigation remain synchronized.
/// Writes are staged beside the destination and atomically committed.
/// </summary>
public sealed class ContentCompareDialogViewModel :
    ParameterizedDialogViewModelBaseAsync<DialogResultBase, ContentCompareNavigationParameter>
{
    private const long MaximumFileBytes = 8L * 1024 * 1024;
    private const int MaximumLines = 200000;
    private const int BytesPerBinaryRow = 64;
    private ContentComparisonLine _selectedRow;
    private string _leftPath = string.Empty;
    private string _rightPath = string.Empty;
    private string _statusMessage = string.Empty;
    private string _leftNewLine = Environment.NewLine;
    private string _rightNewLine = Environment.NewLine;
    private Encoding _leftEncoding = new UTF8Encoding(false);
    private Encoding _rightEncoding = new UTF8Encoding(false);
    private bool _isBusy;
    private bool _isReadOnly;
    private bool _ignoreCase;
    private bool _ignoreWhitespace;

    public ObservableCollection<ContentComparisonLine> Rows { get; } = new();

    public string LeftPath
    {
        get => _leftPath;
        private set => this.RaiseAndSetIfChanged(ref _leftPath, value);
    }

    public string RightPath
    {
        get => _rightPath;
        private set => this.RaiseAndSetIfChanged(ref _rightPath, value);
    }

    public ContentComparisonLine SelectedRow
    {
        get => _selectedRow;
        set => this.RaiseAndSetIfChanged(ref _selectedRow, value);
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

    public bool IsReadOnly
    {
        get => _isReadOnly;
        private set
        {
            if (this.RaiseAndSetIfChanged(ref _isReadOnly, value))
            {
                this.RaisePropertyChanged(nameof(CanCompareText));
            }
        }
    }

    public bool CanCompareText => !IsReadOnly;

    public bool IgnoreCase
    {
        get => _ignoreCase;
        set
        {
            if (this.RaiseAndSetIfChanged(ref _ignoreCase, value))
            {
                UpdateRowComparisonOptions();
            }
        }
    }

    public bool IgnoreWhitespace
    {
        get => _ignoreWhitespace;
        set
        {
            if (this.RaiseAndSetIfChanged(ref _ignoreWhitespace, value))
            {
                UpdateRowComparisonOptions();
            }
        }
    }

    public ICommand PreviousDifferenceCommand { get; }

    public ICommand NextDifferenceCommand { get; }

    public ICommand CopyLeftToRightCommand { get; }

    public ICommand CopyRightToLeftCommand { get; }

    public ICommand SaveLeftCommand { get; }

    public ICommand SaveRightCommand { get; }

    public ContentCompareDialogViewModel()
    {
        PreviousDifferenceCommand = ReactiveCommand.Create(() => SelectDifference(-1));
        NextDifferenceCommand = ReactiveCommand.Create(() => SelectDifference(1));
        CopyLeftToRightCommand = ReactiveCommand.Create(CopyLeftToRight);
        CopyRightToLeftCommand = ReactiveCommand.Create(CopyRightToLeft);
        SaveLeftCommand = ReactiveCommand.CreateFromTask(() => SaveAsync(true));
        SaveRightCommand = ReactiveCommand.CreateFromTask(() => SaveAsync(false));
    }

    public override async Task ActivateAsync(
        ContentCompareNavigationParameter parameter,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(parameter);
        if (!File.Exists(parameter.LeftPath) || !File.Exists(parameter.RightPath))
        {
            throw new FileNotFoundException("Both files must exist before comparison.");
        }

        var leftLength = new FileInfo(parameter.LeftPath).Length;
        var rightLength = new FileInfo(parameter.RightPath).Length;
        if (leftLength > MaximumFileBytes || rightLength > MaximumFileBytes)
        {
            throw new InvalidOperationException(
                $"The editable comparer accepts files up to {MaximumFileBytes / 1024 / 1024} MiB. Use the paged viewer for larger files.");
        }

        IsBusy = true;
        try
        {
            LeftPath = Path.GetFullPath(parameter.LeftPath);
            RightPath = Path.GetFullPath(parameter.RightPath);
            var left = await ReadSnapshotAsync(LeftPath, cancellationToken);
            var right = await ReadSnapshotAsync(RightPath, cancellationToken);
            _leftEncoding = left.Encoding;
            _rightEncoding = right.Encoding;
            _leftNewLine = left.NewLine;
            _rightNewLine = right.NewLine;
            IsReadOnly = left.IsBinary || right.IsBinary;

            Rows.Clear();
            foreach (var row in ContentComparisonEngine.Align(left.Lines, right.Lines))
            {
                Rows.Add(row);
            }

            SelectedRow = Rows.FirstOrDefault(row => row.IsDifferent) ?? Rows.FirstOrDefault();
            UpdateStatus(IsReadOnly ? "Binary comparison loaded in read-only hexadecimal mode" : "Editable text comparison loaded");
        }
        finally
        {
            IsBusy = false;
        }
    }

    private void SelectDifference(int direction)
    {
        if (Rows.Count == 0)
        {
            return;
        }

        var current = SelectedRow is null ? -1 : Rows.IndexOf(SelectedRow);
        for (var offset = 1; offset <= Rows.Count; offset++)
        {
            var index = (current + direction * offset) % Rows.Count;
            if (index < 0)
            {
                index += Rows.Count;
            }

            if (Rows[index].IsDifferent)
            {
                SelectedRow = Rows[index];
                UpdateStatus($"Difference at aligned row {SelectedRow.Number}");
                return;
            }
        }

        UpdateStatus("The files are identical");
    }

    private void CopyLeftToRight()
    {
        if (IsReadOnly)
        {
            UpdateStatus("Binary comparison is read-only");
            return;
        }

        if (SelectedRow is null)
        {
            return;
        }

        SelectedRow.RightText = SelectedRow.LeftText;
        UpdateStatus($"Copied aligned row {SelectedRow.Number} from left to right; save to commit");
    }

    private void CopyRightToLeft()
    {
        if (IsReadOnly)
        {
            UpdateStatus("Binary comparison is read-only");
            return;
        }

        if (SelectedRow is null)
        {
            return;
        }

        SelectedRow.LeftText = SelectedRow.RightText;
        UpdateStatus($"Copied aligned row {SelectedRow.Number} from right to left; save to commit");
    }

    private async Task SaveAsync(bool saveLeft)
    {
        if (IsReadOnly)
        {
            UpdateStatus("Binary comparison is read-only");
            return;
        }

        IsBusy = true;
        try
        {
            var lines = saveLeft
                ? ContentComparisonEngine.BuildLeft(Rows)
                : ContentComparisonEngine.BuildRight(Rows);
            var destination = saveLeft ? LeftPath : RightPath;
            var newLine = saveLeft ? _leftNewLine : _rightNewLine;
            var encoding = saveLeft ? _leftEncoding : _rightEncoding;
            await WriteAtomicAsync(destination, string.Join(newLine, lines), encoding);
            UpdateStatus($"Saved {(saveLeft ? "left" : "right")} file atomically");
        }
        catch (Exception exception)
        {
            UpdateStatus($"Save failed: {exception.Message}");
        }
        finally
        {
            IsBusy = false;
        }
    }

    private void UpdateStatus(string prefix)
    {
        var differences = Rows.Count(row => row.IsDifferent);
        StatusMessage = $"{prefix}. {Rows.Count:N0} aligned row(s), {differences:N0} difference(s).";
    }

    private void UpdateRowComparisonOptions()
    {
        foreach (var row in Rows)
        {
            row.IgnoreCase = IgnoreCase;
            row.IgnoreWhitespace = IgnoreWhitespace;
        }

        UpdateStatus("Comparison options updated");
    }

    private static async Task<TextSnapshot> ReadSnapshotAsync(string path, CancellationToken cancellationToken)
    {
        var encoding = await DetectEncodingAsync(path, cancellationToken);
        try
        {
            var text = await File.ReadAllTextAsync(path, encoding, cancellationToken);
            if (ContainsBinaryControlCharacters(text))
            {
                return await ReadBinarySnapshotAsync(path, encoding, cancellationToken);
            }

            var newLine = text.Contains("\r\n", StringComparison.Ordinal)
                ? "\r\n"
                : text.Contains('\n') ? "\n" : text.Contains('\r') ? "\r" : Environment.NewLine;
            var normalized = text.Replace("\r\n", "\n", StringComparison.Ordinal).Replace('\r', '\n');
            var lines = normalized.Split('\n');
            if (lines.Length > MaximumLines)
            {
                throw new InvalidOperationException($"The comparer accepts at most {MaximumLines:N0} lines per file.");
            }
            return new TextSnapshot(lines, newLine, encoding, false);
        }
        catch (DecoderFallbackException)
        {
            return await ReadBinarySnapshotAsync(path, encoding, cancellationToken);
        }
    }

    private static bool ContainsBinaryControlCharacters(string text)
    {
        var controlCount = 0;
        foreach (var character in text)
        {
            if (character == '\0')
            {
                return true;
            }

            if (char.IsControl(character) && character is not '\t' and not '\n' and not '\r' and not '\f')
            {
                controlCount++;
            }
        }

        return controlCount >= 2 && controlCount * 100 >= text.Length;
    }

    private static async Task<TextSnapshot> ReadBinarySnapshotAsync(
        string path,
        Encoding encoding,
        CancellationToken cancellationToken)
    {
        var bytes = await File.ReadAllBytesAsync(path, cancellationToken);
        var lines = new List<string>((bytes.Length + BytesPerBinaryRow - 1) / BytesPerBinaryRow);
        for (var offset = 0; offset < bytes.Length; offset += BytesPerBinaryRow)
        {
            var count = Math.Min(BytesPerBinaryRow, bytes.Length - offset);
            var hex = Convert.ToHexString(bytes.AsSpan(offset, count));
            lines.Add($"{offset:X8}  {GroupHex(hex)}");
        }
        if (lines.Count == 0)
        {
            lines.Add("00000000");
        }
        return new TextSnapshot(lines, Environment.NewLine, encoding, true);
    }

    private static string GroupHex(string value)
    {
        var builder = new StringBuilder(value.Length + value.Length / 2);
        for (var index = 0; index < value.Length; index += 2)
        {
            if (index > 0)
            {
                builder.Append(' ');
            }
            builder.Append(value, index, Math.Min(2, value.Length - index));
        }
        return builder.ToString();
    }

    private static async Task<Encoding> DetectEncodingAsync(string path, CancellationToken cancellationToken)
    {
        var header = new byte[4];
        await using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite,
            header.Length, FileOptions.Asynchronous | FileOptions.SequentialScan);
        var read = await stream.ReadAsync(header.AsMemory(0, header.Length), cancellationToken);
        if (read >= 4 && header[0] == 0x00 && header[1] == 0x00 && header[2] == 0xFE && header[3] == 0xFF)
        {
            return new UTF32Encoding(true, true, true);
        }
        if (read >= 4 && header[0] == 0xFF && header[1] == 0xFE && header[2] == 0x00 && header[3] == 0x00)
        {
            return new UTF32Encoding(false, true, true);
        }
        if (read >= 3 && header[0] == 0xEF && header[1] == 0xBB && header[2] == 0xBF)
        {
            return new UTF8Encoding(true, true);
        }
        if (read >= 2 && header[0] == 0xFE && header[1] == 0xFF)
        {
            return new UnicodeEncoding(true, true, true);
        }
        if (read >= 2 && header[0] == 0xFF && header[1] == 0xFE)
        {
            return new UnicodeEncoding(false, true, true);
        }

        return new UTF8Encoding(false, true);
    }

    private static async Task WriteAtomicAsync(string destination, string content, Encoding encoding)
    {
        var directory = Path.GetDirectoryName(destination) ??
                        throw new InvalidOperationException("The destination directory is unavailable.");
        var temporary = Path.Combine(directory, $".{Path.GetFileName(destination)}.rikercommander-compare-{Guid.NewGuid():N}.tmp");
        try
        {
            await using (var stream = new FileStream(temporary, new FileStreamOptions
                         {
                             Mode = FileMode.CreateNew,
                             Access = FileAccess.Write,
                             Share = FileShare.None,
                             Options = FileOptions.Asynchronous | FileOptions.WriteThrough
                         }))
            await using (var writer = new StreamWriter(stream, encoding, 4096, true))
            {
                await writer.WriteAsync(content);
                await writer.FlushAsync();
                stream.Flush(true);
            }

            File.Move(temporary, destination, true);
        }
        finally
        {
            if (File.Exists(temporary))
            {
                File.Delete(temporary);
            }
        }
    }

    private sealed record TextSnapshot(
        IReadOnlyList<string> Lines,
        string NewLine,
        Encoding Encoding,
        bool IsBinary);
}
