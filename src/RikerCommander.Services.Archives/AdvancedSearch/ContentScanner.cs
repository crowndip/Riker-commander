using System;
using System.IO;
using System.Text;
using System.Threading;
using RikerCommander.Services.Abstractions.AdvancedSearch;

namespace RikerCommander.Services.Archives.AdvancedSearch;

internal readonly struct ContentScanResult
{
    public ContentScanResult(bool found, string summary, bool truncated, long bytesRead)
    {
        Found = found;
        Summary = summary;
        Truncated = truncated;
        BytesRead = bytesRead;
    }

    public bool Found { get; }

    public string Summary { get; }

    /// <summary>The byte budget ended before the stream did.</summary>
    public bool Truncated { get; }

    public long BytesRead { get; }
}

/// <summary>
/// Streaming text search that never loads a whole stream. A tail of pattern.Length - 1 characters is carried
/// between buffers so matches spanning read boundaries are found. Handles UTF-8/16/32 BOMs and BOM-less UTF-16.
/// </summary>
internal static class ContentScanner
{
    private const int ChunkBytes = 64 * 1024;
    private const int SniffBytes = 512;

    static ContentScanner() => Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);

    public static ContentScanResult Scan(
        Stream stream,
        string pattern,
        bool matchCase,
        long maxBytes,
        CancellationToken cancellationToken,
        int chunkBytes = ChunkBytes,
        AdvancedSearchTextEncoding textEncoding = AdvancedSearchTextEncoding.AutoDetect)
    {
        var comparison = matchCase ? StringComparison.Ordinal : StringComparison.OrdinalIgnoreCase;
        var buffer = new byte[chunkBytes];
        var read = ReadFully(stream, buffer, 0, (int) Math.Min(buffer.Length, maxBytes));
        long total = read;
        if (read == 0)
        {
            return new ContentScanResult(false, string.Empty, false, 0);
        }

        var detectedEncoding = DetectEncoding(buffer, read, out var skip);
        var encoding = textEncoding switch
        {
            AdvancedSearchTextEncoding.AutoDetect => detectedEncoding,
            AdvancedSearchTextEncoding.Utf8 => new UTF8Encoding(false),
            AdvancedSearchTextEncoding.Utf16LittleEndian => new UnicodeEncoding(false, false),
            AdvancedSearchTextEncoding.Utf16BigEndian => new UnicodeEncoding(true, false),
            AdvancedSearchTextEncoding.Utf32LittleEndian => new UTF32Encoding(false, false),
            AdvancedSearchTextEncoding.Utf32BigEndian => new UTF32Encoding(true, false),
            AdvancedSearchTextEncoding.Ascii => Encoding.ASCII,
            AdvancedSearchTextEncoding.Iso8859_1 => Encoding.Latin1,
            AdvancedSearchTextEncoding.Windows874 => Encoding.GetEncoding(874),
            AdvancedSearchTextEncoding.Windows1250 => Encoding.GetEncoding(1250),
            AdvancedSearchTextEncoding.Windows1251 => Encoding.GetEncoding(1251),
            AdvancedSearchTextEncoding.Windows1252 => Encoding.GetEncoding(1252),
            AdvancedSearchTextEncoding.Windows1253 => Encoding.GetEncoding(1253),
            AdvancedSearchTextEncoding.Windows1254 => Encoding.GetEncoding(1254),
            AdvancedSearchTextEncoding.Windows1255 => Encoding.GetEncoding(1255),
            AdvancedSearchTextEncoding.Windows1256 => Encoding.GetEncoding(1256),
            AdvancedSearchTextEncoding.Windows1257 => Encoding.GetEncoding(1257),
            AdvancedSearchTextEncoding.Windows1258 => Encoding.GetEncoding(1258),
            AdvancedSearchTextEncoding.Dos437 => Encoding.GetEncoding(437),
            AdvancedSearchTextEncoding.Dos850 => Encoding.GetEncoding(850),
            AdvancedSearchTextEncoding.Dos852 => Encoding.GetEncoding(852),
            AdvancedSearchTextEncoding.Dos866 => Encoding.GetEncoding(866),
            AdvancedSearchTextEncoding.Iso8859_2 => Encoding.GetEncoding(28592),
            AdvancedSearchTextEncoding.Iso8859_5 => Encoding.GetEncoding(28595),
            AdvancedSearchTextEncoding.Iso8859_7 => Encoding.GetEncoding(28597),
            AdvancedSearchTextEncoding.Iso8859_9 => Encoding.GetEncoding(28599),
            AdvancedSearchTextEncoding.Iso8859_15 => Encoding.GetEncoding(28605),
            AdvancedSearchTextEncoding.Koi8R => Encoding.GetEncoding(20866),
            AdvancedSearchTextEncoding.Koi8U => Encoding.GetEncoding(21866),
            AdvancedSearchTextEncoding.ShiftJis => Encoding.GetEncoding(932),
            AdvancedSearchTextEncoding.EucJp => Encoding.GetEncoding(51932),
            AdvancedSearchTextEncoding.Gb2312 => Encoding.GetEncoding(936),
            AdvancedSearchTextEncoding.Big5 => Encoding.GetEncoding(950),
            AdvancedSearchTextEncoding.EucKr => Encoding.GetEncoding(51949),
            AdvancedSearchTextEncoding.Dos737 => Encoding.GetEncoding(737),
            AdvancedSearchTextEncoding.Dos775 => Encoding.GetEncoding(775),
            AdvancedSearchTextEncoding.Dos855 => Encoding.GetEncoding(855),
            AdvancedSearchTextEncoding.Dos857 => Encoding.GetEncoding(857),
            AdvancedSearchTextEncoding.Dos858 => Encoding.GetEncoding(858),
            AdvancedSearchTextEncoding.Dos860 => Encoding.GetEncoding(860),
            AdvancedSearchTextEncoding.Dos861 => Encoding.GetEncoding(861),
            AdvancedSearchTextEncoding.Dos863 => Encoding.GetEncoding(863),
            AdvancedSearchTextEncoding.Dos865 => Encoding.GetEncoding(865),
            AdvancedSearchTextEncoding.Dos869 => Encoding.GetEncoding(869),
            AdvancedSearchTextEncoding.Iso8859_3 => Encoding.GetEncoding(28593),
            AdvancedSearchTextEncoding.Iso8859_4 => Encoding.GetEncoding(28594),
            AdvancedSearchTextEncoding.Iso8859_6 => Encoding.GetEncoding(28596),
            AdvancedSearchTextEncoding.Iso8859_8 => Encoding.GetEncoding(28598),
            AdvancedSearchTextEncoding.Iso8859_13 => Encoding.GetEncoding(28603),
            _ => throw new ArgumentOutOfRangeException(nameof(textEncoding))
        };
        var decoder = encoding.GetDecoder();
        var carryCapacity = pattern.Length - 1;
        var window = new char[carryCapacity + encoding.GetMaxCharCount(chunkBytes) + 1];
        var carry = 0;
        long linesBefore = 0;
        var offset = skip;

        while (true)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var decoded = decoder.GetChars(buffer, offset, read - offset, window, carry, false);
            var length = carry + decoded;
            var span = window.AsSpan(0, length);
            var index = span.IndexOf(pattern.AsSpan(), comparison);
            if (index >= 0)
            {
                return new ContentScanResult(true, BuildSummary(span, index, pattern.Length, linesBefore), false, total);
            }

            var keep = Math.Min(length, carryCapacity);
            var consumed = length - keep;
            linesBefore += CountNewLines(span[..consumed]);
            span[consumed..].CopyTo(window);
            carry = keep;

            if (total >= maxBytes)
            {
                var more = stream.ReadByte() >= 0;
                return new ContentScanResult(false, string.Empty, more, total);
            }

            read = ReadFully(stream, buffer, 0, (int) Math.Min(buffer.Length, maxBytes - total));
            if (read == 0)
            {
                return new ContentScanResult(false, string.Empty, false, total);
            }

            total += read;
            offset = 0;
        }
    }

    private static string BuildSummary(ReadOnlySpan<char> span, int index, int length, long linesBefore)
    {
        var line = linesBefore + 1 + CountNewLines(span[..index]);
        var start = Math.Max(0, index - 40);
        var end = Math.Min(span.Length, index + length + 60);
        var builder = new StringBuilder(end - start + 16);
        builder.Append("line ").Append(line).Append(": ");
        if (start > 0)
        {
            builder.Append('…');
        }

        foreach (var c in span[start..end])
        {
            builder.Append(char.IsControl(c) ? ' ' : c);
        }

        if (end < span.Length)
        {
            builder.Append('…');
        }

        return builder.ToString().TrimEnd();
    }

    private static long CountNewLines(ReadOnlySpan<char> span)
    {
        long count = 0;
        foreach (var c in span)
        {
            if (c == '\n')
            {
                count++;
            }
        }

        return count;
    }

    private static int ReadFully(Stream stream, byte[] buffer, int offset, int count)
    {
        var total = 0;
        while (total < count)
        {
            var read = stream.Read(buffer, offset + total, count - total);
            if (read == 0)
            {
                break;
            }

            total += read;
        }

        return total;
    }

    internal static Encoding DetectEncoding(byte[] bytes, int length, out int bomLength)
    {
        bomLength = 0;
        if (length >= 4 && bytes[0] == 0xFF && bytes[1] == 0xFE && bytes[2] == 0 && bytes[3] == 0)
        {
            bomLength = 4;
            return new UTF32Encoding(false, true);
        }

        if (length >= 4 && bytes[0] == 0 && bytes[1] == 0 && bytes[2] == 0xFE && bytes[3] == 0xFF)
        {
            bomLength = 4;
            return new UTF32Encoding(true, true);
        }

        if (length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF)
        {
            bomLength = 3;
            return new UTF8Encoding(false);
        }

        if (length >= 2 && bytes[0] == 0xFF && bytes[1] == 0xFE)
        {
            bomLength = 2;
            return new UnicodeEncoding(false, false);
        }

        if (length >= 2 && bytes[0] == 0xFE && bytes[1] == 0xFF)
        {
            bomLength = 2;
            return new UnicodeEncoding(true, false);
        }

        // BOM-less UTF-16 text is mostly ASCII, so one byte of each pair is NUL.
        var sample = Math.Min(length, SniffBytes) & ~1;
        if (sample >= 8)
        {
            var evenNul = 0;
            var oddNul = 0;
            for (var i = 0; i < sample; i += 2)
            {
                evenNul += bytes[i] == 0 ? 1 : 0;
                oddNul += bytes[i + 1] == 0 ? 1 : 0;
            }

            var pairs = sample / 2;
            if (oddNul * 10 >= pairs * 3 && evenNul == 0)
            {
                return new UnicodeEncoding(false, false);
            }

            if (evenNul * 10 >= pairs * 3 && oddNul == 0)
            {
                return new UnicodeEncoding(true, false);
            }
        }

        return new UTF8Encoding(false);
    }
}
