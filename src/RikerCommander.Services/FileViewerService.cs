using System;
using System.Buffers;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using RikerCommander.Services.Abstractions;
using RikerCommander.Services.Abstractions.Models.Viewer;

namespace RikerCommander.Services;

public sealed class FileViewerService : IFileViewerService
{
    public const int DefaultPageSize = 64 * 1024;
    public const int MaximumPageSize = 1024 * 1024;
    public const int MaximumSearchQueryLength = 4096;

    private readonly IFileService _fileService;

    static FileViewerService()
    {
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
    }

    public FileViewerService(IFileService fileService)
    {
        _fileService = fileService ?? throw new ArgumentNullException(nameof(fileService));
    }

    public async Task<FileViewerPage> ReadPageAsync(
        string filePath,
        long offset,
        int pageSize,
        FileViewerMode mode,
        string encodingName = null,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(filePath))
        {
            throw new ArgumentException("A file path is required.", nameof(filePath));
        }

        if (offset < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(offset));
        }

        if (pageSize <= 0 || pageSize > MaximumPageSize)
        {
            throw new ArgumentOutOfRangeException(nameof(pageSize),
                $"Page size must be between 1 and {MaximumPageSize} bytes.");
        }

        cancellationToken.ThrowIfCancellationRequested();
        using var stream = _fileService.OpenRead(filePath);
        if (!stream.CanRead || !stream.CanSeek)
        {
            throw new NotSupportedException("The internal viewer requires a readable, seekable stream.");
        }

        var length = stream.Length;
        var detectedEncoding = ResolveEncoding(stream, encodingName);
        var safeOffset = Math.Min(offset, length);
        if (mode == FileViewerMode.Text)
        {
            safeOffset = AlignTextOffset(stream, safeOffset, detectedEncoding.Encoding,
                detectedEncoding.PreambleLength);
        }

        stream.Seek(safeOffset, SeekOrigin.Begin);
        var bytesToRead = (int) Math.Min(pageSize, length - safeOffset);
        var rented = ArrayPool<byte>.Shared.Rent(Math.Max(bytesToRead, 1));
        try
        {
            var bytesRead = 0;
            while (bytesRead < bytesToRead)
            {
                var read = await stream.ReadAsync(
                    rented.AsMemory(bytesRead, bytesToRead - bytesRead),
                    cancellationToken);
                if (read == 0)
                {
                    break;
                }

                bytesRead += read;
            }

            var preambleLength = safeOffset == 0 ? detectedEncoding.PreambleLength : 0;
            if (mode == FileViewerMode.Text && safeOffset + bytesRead < length)
            {
                bytesRead = GetCompleteTextByteCount(
                    rented,
                    bytesRead,
                    detectedEncoding.Encoding,
                    preambleLength);
            }

            var content = mode == FileViewerMode.Hex
                ? FormatHex(rented, bytesRead, safeOffset)
                : DecodeText(rented, bytesRead, detectedEncoding.Encoding, preambleLength);

            return new FileViewerPage
            {
                FilePath = filePath,
                Offset = safeOffset,
                BytesRead = bytesRead,
                FileLength = length,
                Content = content,
                EncodingName = detectedEncoding.Encoding.WebName,
                PreambleLength = preambleLength,
                IsProbablyBinary = mode == FileViewerMode.Text
                    ? IsProbablyBinaryText(content)
                    : IsProbablyBinaryBytes(rented, bytesRead)
            };
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(rented, true);
        }
    }

    public async Task<FileViewerSearchHit> FindNextAsync(
        string filePath,
        string query,
        long startOffset,
        int pageSize,
        bool matchCase,
        string encodingName = null,
        bool wrap = true,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(filePath))
        {
            throw new ArgumentException("A file path is required.", nameof(filePath));
        }

        if (string.IsNullOrEmpty(query))
        {
            throw new ArgumentException("Search text is required.", nameof(query));
        }

        if (query.Length > MaximumSearchQueryLength)
        {
            throw new ArgumentOutOfRangeException(nameof(query),
                $"Search text cannot exceed {MaximumSearchQueryLength} characters.");
        }

        if (startOffset < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(startOffset));
        }

        if (pageSize <= 0 || pageSize > MaximumPageSize)
        {
            throw new ArgumentOutOfRangeException(nameof(pageSize),
                $"Page size must be between 1 and {MaximumPageSize} bytes.");
        }

        cancellationToken.ThrowIfCancellationRequested();
        using var stream = _fileService.OpenRead(filePath);
        if (!stream.CanRead || !stream.CanSeek)
        {
            throw new NotSupportedException("Full-file search requires a readable, seekable stream.");
        }

        var length = stream.Length;
        var normalizedStart = Math.Min(startOffset, length);
        var detectedEncoding = ResolveEncoding(stream, encodingName);
        var queryBytes = detectedEncoding.Encoding.GetMaxByteCount(query.Length);
        if (queryBytes >= pageSize)
        {
            throw new ArgumentException("Search text is too long for the selected viewer page size.", nameof(query));
        }

        var overlap = Math.Max(8, queryBytes);
        var hit = await SearchRangeAsync(
            filePath,
            query,
            normalizedStart,
            length,
            pageSize,
            overlap,
            matchCase,
            encodingName,
            false,
            cancellationToken);
        if (hit is not null || !wrap || normalizedStart == 0)
        {
            return hit;
        }

        return await SearchRangeAsync(
            filePath,
            query,
            0,
            normalizedStart,
            pageSize,
            overlap,
            matchCase,
            encodingName,
            true,
            cancellationToken);
    }

    public FileViewerSearchResult FindInPage(
        string content,
        string query,
        bool matchCase,
        int maximumMatches = 1000)
    {
        if (maximumMatches <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(maximumMatches));
        }

        if (string.IsNullOrEmpty(content) || string.IsNullOrEmpty(query))
        {
            return new FileViewerSearchResult
            {
                Query = query ?? string.Empty,
                CharacterOffsets = Array.Empty<int>(),
                WasTruncated = false
            };
        }

        var comparison = matchCase
            ? StringComparison.Ordinal
            : StringComparison.OrdinalIgnoreCase;
        var matches = new List<int>(Math.Min(maximumMatches, 64));
        var searchOffset = 0;
        while (searchOffset <= content.Length - query.Length)
        {
            var match = content.IndexOf(query, searchOffset, comparison);
            if (match < 0)
            {
                break;
            }

            if (matches.Count == maximumMatches)
            {
                return new FileViewerSearchResult
                {
                    Query = query,
                    CharacterOffsets = matches,
                    WasTruncated = true
                };
            }

            matches.Add(match);
            searchOffset = match + Math.Max(query.Length, 1);
        }

        return new FileViewerSearchResult
        {
            Query = query,
            CharacterOffsets = matches,
            WasTruncated = false
        };
    }

    private async Task<FileViewerSearchHit> SearchRangeAsync(
        string filePath,
        string query,
        long rangeStart,
        long rangeEnd,
        int pageSize,
        int overlap,
        bool matchCase,
        string encodingName,
        bool wrapped,
        CancellationToken cancellationToken)
    {
        if (rangeStart >= rangeEnd)
        {
            return null;
        }

        var comparison = matchCase
            ? StringComparison.Ordinal
            : StringComparison.OrdinalIgnoreCase;
        var scanOffset = rangeStart;
        while (scanOffset < rangeEnd)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var page = await ReadPageAsync(
                filePath,
                scanOffset,
                pageSize,
                FileViewerMode.Text,
                encodingName,
                cancellationToken);
            if (page.BytesRead == 0)
            {
                break;
            }

            var encoding = Encoding.GetEncoding(page.EncodingName);
            var characterOffset = 0;
            while (characterOffset <= page.Content.Length - query.Length)
            {
                var match = page.Content.IndexOf(query, characterOffset, comparison);
                if (match < 0)
                {
                    break;
                }

                var matchedText = page.Content.Substring(match, query.Length);
                var byteOffset = page.Offset + page.PreambleLength +
                                 encoding.GetByteCount(page.Content.Substring(0, match));
                var byteLength = encoding.GetByteCount(matchedText);
                if (byteOffset >= rangeStart && byteOffset < rangeEnd)
                {
                    return new FileViewerSearchHit
                    {
                        Page = page,
                        CharacterOffset = match,
                        CharacterLength = query.Length,
                        ByteOffset = byteOffset,
                        ByteLength = byteLength,
                        Wrapped = wrapped
                    };
                }

                characterOffset = match + Math.Max(query.Length, 1);
            }

            if (!page.HasNextPage)
            {
                break;
            }

            var nextOffset = page.Offset + Math.Max(1, page.BytesRead - overlap);
            if (nextOffset <= scanOffset)
            {
                nextOffset = scanOffset + 1;
            }

            scanOffset = nextOffset;
        }

        return null;
    }

    private static (Encoding Encoding, int PreambleLength) ResolveEncoding(Stream stream, string encodingName)
    {
        var originalPosition = stream.Position;
        try
        {
            stream.Seek(0, SeekOrigin.Begin);
            var sample = new byte[512];
            var count = stream.Read(sample, 0, sample.Length);
            if (!string.IsNullOrWhiteSpace(encodingName))
            {
                var selected = string.Equals(encodingName, "ibm858", StringComparison.OrdinalIgnoreCase)
                    ? Encoding.GetEncoding(858)
                    : Encoding.GetEncoding(encodingName);
                return (selected, HasPreamble(sample, count, selected.GetPreamble())
                    ? selected.GetPreamble().Length
                    : 0);
            }

            if (count >= 4 && sample[0] == 0x00 && sample[1] == 0x00 && sample[2] == 0xFE && sample[3] == 0xFF)
            {
                return (new UTF32Encoding(true, true), 4);
            }

            if (count >= 4 && sample[0] == 0xFF && sample[1] == 0xFE && sample[2] == 0x00 && sample[3] == 0x00)
            {
                return (Encoding.UTF32, 4);
            }

            if (count >= 3 && sample[0] == 0xEF && sample[1] == 0xBB && sample[2] == 0xBF)
            {
                return (new UTF8Encoding(true), 3);
            }

            if (count >= 2 && sample[0] == 0xFE && sample[1] == 0xFF)
            {
                return (Encoding.BigEndianUnicode, 2);
            }

            if (count >= 2 && sample[0] == 0xFF && sample[1] == 0xFE)
            {
                return (Encoding.Unicode, 2);
            }

            var inferred = InferBomlessUnicodeEncoding(sample, count);
            if (inferred is not null)
            {
                return (inferred, 0);
            }

            return (new UTF8Encoding(false), 0);
        }
        finally
        {
            stream.Seek(originalPosition, SeekOrigin.Begin);
        }
    }

    private static bool HasPreamble(byte[] sample, int count, byte[] preamble)
    {
        if (preamble.Length == 0 || count < preamble.Length)
        {
            return false;
        }

        for (var index = 0; index < preamble.Length; index++)
        {
            if (sample[index] != preamble[index])
            {
                return false;
            }
        }

        return true;
    }

    private static Encoding InferBomlessUnicodeEncoding(byte[] sample, int count)
    {
        if (count < 8)
        {
            return null;
        }

        var groupsOfFour = count / 4;
        var zeroByColumn = new int[4];
        for (var index = 0; index < groupsOfFour * 4; index++)
        {
            if (sample[index] == 0)
            {
                zeroByColumn[index % 4]++;
            }
        }

        if (groupsOfFour >= 2)
        {
            if (zeroByColumn[1] * 4 >= groupsOfFour * 3 &&
                zeroByColumn[2] * 4 >= groupsOfFour * 3 &&
                zeroByColumn[3] * 4 >= groupsOfFour * 3 &&
                zeroByColumn[0] * 4 < groupsOfFour)
            {
                return new UTF32Encoding(false, false);
            }

            if (zeroByColumn[0] * 4 >= groupsOfFour * 3 &&
                zeroByColumn[1] * 4 >= groupsOfFour * 3 &&
                zeroByColumn[2] * 4 >= groupsOfFour * 3 &&
                zeroByColumn[3] * 4 < groupsOfFour)
            {
                return new UTF32Encoding(true, false);
            }
        }

        var pairs = count / 2;
        var evenZeros = 0;
        var oddZeros = 0;
        for (var pair = 0; pair < pairs; pair++)
        {
            evenZeros += sample[pair * 2] == 0 ? 1 : 0;
            oddZeros += sample[pair * 2 + 1] == 0 ? 1 : 0;
        }

        if (oddZeros * 4 >= pairs * 3 && evenZeros * 4 < pairs)
        {
            return new UnicodeEncoding(false, false);
        }

        if (evenZeros * 4 >= pairs * 3 && oddZeros * 4 < pairs)
        {
            return new UnicodeEncoding(true, false);
        }

        return null;
    }

    private static long AlignTextOffset(
        Stream stream,
        long offset,
        Encoding encoding,
        int preambleLength)
    {
        if (offset <= preambleLength)
        {
            return 0;
        }

        var codeUnitSize = encoding.CodePage switch
        {
            1200 or 1201 => 2,
            12000 or 12001 => 4,
            _ => 1
        };
        if (codeUnitSize > 1)
        {
            return preambleLength + (offset - preambleLength) / codeUnitSize * codeUnitSize;
        }

        if (encoding.CodePage != Encoding.UTF8.CodePage || offset >= stream.Length)
        {
            return offset;
        }

        var originalPosition = stream.Position;
        try
        {
            var aligned = offset;
            for (var index = 0; index < 3 && aligned > preambleLength; index++)
            {
                stream.Seek(aligned, SeekOrigin.Begin);
                var value = stream.ReadByte();
                if (value < 0 || (value & 0xC0) != 0x80)
                {
                    break;
                }

                aligned--;
            }

            return aligned;
        }
        finally
        {
            stream.Seek(originalPosition, SeekOrigin.Begin);
        }
    }

    private static int GetCompleteTextByteCount(
        byte[] bytes,
        int count,
        Encoding encoding,
        int preambleLength)
    {
        var dataStart = Math.Min(preambleLength, count);
        var dataLength = count - dataStart;
        if (dataLength == 0)
        {
            return count;
        }

        if (encoding.CodePage is 12000 or 12001)
        {
            return count - dataLength % 4;
        }

        if (encoding.CodePage is 1200 or 1201)
        {
            var completeCount = count - dataLength % 2;
            if (completeCount - dataStart >= 2)
            {
                var last = encoding.CodePage == 1200
                    ? bytes[completeCount - 2] | bytes[completeCount - 1] << 8
                    : bytes[completeCount - 2] << 8 | bytes[completeCount - 1];
                if (last is >= 0xD800 and <= 0xDBFF)
                {
                    completeCount -= 2;
                }
            }

            return completeCount;
        }

        if (encoding.CodePage != Encoding.UTF8.CodePage)
        {
            return count;
        }

        var lead = count - 1;
        while (lead >= dataStart && (bytes[lead] & 0xC0) == 0x80)
        {
            lead--;
        }

        if (lead < dataStart)
        {
            return dataStart;
        }

        var leadByte = bytes[lead];
        var expectedLength = leadByte switch
        {
            <= 0x7F => 1,
            >= 0xC2 and <= 0xDF => 2,
            >= 0xE0 and <= 0xEF => 3,
            >= 0xF0 and <= 0xF4 => 4,
            _ => 1
        };
        return count - lead < expectedLength ? lead : count;
    }

    private static string DecodeText(byte[] bytes, int count, Encoding encoding, int preambleLength)
    {
        var skip = Math.Min(preambleLength, count);
        return encoding.GetString(bytes, skip, count - skip);
    }

    private static string FormatHex(byte[] bytes, int count, long initialOffset)
    {
        if (count == 0)
        {
            return string.Empty;
        }

        var builder = new StringBuilder(((count + 15) / 16) * 80);
        for (var row = 0; row < count; row += 16)
        {
            builder.Append((initialOffset + row).ToString("X16"));
            builder.Append("  ");
            var rowLength = Math.Min(16, count - row);
            for (var column = 0; column < 16; column++)
            {
                if (column < rowLength)
                {
                    builder.Append(bytes[row + column].ToString("X2"));
                }
                else
                {
                    builder.Append("  ");
                }

                builder.Append(column == 7 ? "  " : " ");
            }

            builder.Append(" |");
            for (var column = 0; column < rowLength; column++)
            {
                var value = bytes[row + column];
                builder.Append(value is >= 32 and <= 126 ? (char) value : '.');
            }

            builder.AppendLine("|");
        }

        return builder.ToString();
    }

    private static bool IsProbablyBinaryBytes(byte[] bytes, int count)
    {
        if (count == 0)
        {
            return false;
        }

        var sampleLength = Math.Min(count, 8192);
        var suspicious = 0;
        for (var index = 0; index < sampleLength; index++)
        {
            var value = bytes[index];
            if (value == 0)
            {
                return true;
            }

            if (value < 0x09 || value is > 0x0D and < 0x20)
            {
                suspicious++;
            }
        }

        return suspicious > sampleLength / 20;
    }

    private static bool IsProbablyBinaryText(string content)
    {
        if (string.IsNullOrEmpty(content))
        {
            return false;
        }

        var sampleLength = Math.Min(content.Length, 8192);
        var suspicious = 0;
        for (var index = 0; index < sampleLength; index++)
        {
            var value = content[index];
            if (value == '\0')
            {
                return true;
            }

            if (char.IsControl(value) && value is not '\t' and not '\n' and not '\r' and not '\f')
            {
                suspicious++;
            }
        }

        return suspicious > sampleLength / 20;
    }
}
