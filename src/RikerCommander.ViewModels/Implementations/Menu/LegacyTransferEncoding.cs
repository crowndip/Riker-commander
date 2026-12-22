using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace RikerCommander.ViewModels.Implementations.Menu;

/// <summary>
/// Total Commander compatible text transfer encodings used by the Files menu.
/// Supports a single MIME/Base64 attachment envelope, classic uuencode and
/// xxencode framing, and BinHex 4.0 decoding.
/// </summary>
public static class LegacyTransferEncoding
{
    private const string BinHexAlphabet = "!\"#$%&'()*+,-012345689@ABCDEFGHIJKLMNPQRSTUVXYZ[`abcdefhijklmpqr";

    public static string EncodeMime(byte[] data, string fileName)
    {
        ArgumentNullException.ThrowIfNull(data);
        var safeName = Path.GetFileName(fileName);
        if (string.IsNullOrWhiteSpace(safeName) || safeName.IndexOfAny(new[] {'\r', '\n', '\0', '"'}) >= 0)
        {
            throw new ArgumentException("A safe file name is required.", nameof(fileName));
        }

        var builder = new StringBuilder()
            .AppendLine("MIME-Version: 1.0")
            .Append("Content-Type: application/octet-stream; name=\"").Append(safeName).AppendLine("\"")
            .AppendLine("Content-Transfer-Encoding: base64")
            .Append("Content-Disposition: attachment; filename=\"").Append(safeName).AppendLine("\"")
            .AppendLine();
        var base64 = Convert.ToBase64String(data);
        for (var offset = 0; offset < base64.Length; offset += 76)
        {
            builder.AppendLine(base64.Substring(offset, Math.Min(76, base64.Length - offset)));
        }

        return builder.ToString();
    }

    public static byte[] DecodeMime(string text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            throw new InvalidDataException("Encoded text is empty.");
        }

        using var reader = new StringReader(text);
        using var output = new MemoryStream();
        DecodeMime(reader, output);
        return output.ToArray();
    }

    public static void DecodeMime(TextReader input, Stream output)
    {
        ArgumentNullException.ThrowIfNull(input);
        ArgumentNullException.ThrowIfNull(output);

        var pending = new List<string>();
        var payloadStarted = false;
        var sawInput = false;
        while (input.ReadLine() is { } line)
        {
            sawInput = true;
            if (!payloadStarted)
            {
                if (line.Length == 0 && pending.Any(value =>
                        value.StartsWith("Content-Transfer-Encoding:", StringComparison.OrdinalIgnoreCase)))
                {
                    payloadStarted = true;
                    pending.Clear();
                    continue;
                }

                if (line.Contains(':') || line.Length == 0)
                {
                    pending.Add(line);
                    continue;
                }

                payloadStarted = true;
                foreach (var pendingLine in pending)
                {
                    WriteBase64Line(pendingLine, output);
                }
                pending.Clear();
            }

            if (line.StartsWith("--", StringComparison.Ordinal))
            {
                break;
            }
            WriteBase64Line(line, output);
        }

        if (!sawInput)
        {
            throw new InvalidDataException("Encoded text is empty.");
        }
        if (!payloadStarted && pending.Any(value =>
                value.StartsWith("Content-Transfer-Encoding:", StringComparison.OrdinalIgnoreCase)))
        {
            throw new InvalidDataException("The MIME header is not terminated by a blank line.");
        }
    }

    private static void WriteBase64Line(string line, Stream output)
    {
        if (string.IsNullOrWhiteSpace(line))
        {
            return;
        }

        var bytes = Convert.FromBase64String(line.Trim());
        output.Write(bytes, 0, bytes.Length);
    }

    private const string XxAlphabet = "+-0123456789ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz";

    public static string EncodeUu(byte[] data, string fileName, int mode = 644) =>
        EncodeSixBit(data, fileName, mode, EncodeUuValue, EncodeUuLength, "`");

    public static string EncodeXx(byte[] data, string fileName, int mode = 644) =>
        EncodeSixBit(data, fileName, mode, value => XxAlphabet[value], value => XxAlphabet[value], "+");

    public static byte[] DecodeUu(string text) => DecodeSixBit(text, DecodeUuValue, DecodeUuValue);

    public static byte[] DecodeXx(string text) => DecodeSixBit(text, DecodeXxValue, DecodeXxValue);

    public static void DecodeUu(TextReader input, Stream output) =>
        DecodeSixBit(input, output, DecodeUuValue, DecodeUuValue);

    public static void DecodeXx(TextReader input, Stream output) =>
        DecodeSixBit(input, output, DecodeXxValue, DecodeXxValue);

    /// <summary>
    /// Decodes a classic BinHex 4.0 (HQX) document and validates its header,
    /// data-fork and resource-fork CRC values. The caller normally writes the
    /// data fork to the destination file; the resource fork remains available
    /// to platform-specific callers.
    /// </summary>
    public static BinHexDecodedFile DecodeBinHex(string text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            throw new InvalidDataException("Encoded text is empty.");
        }

        var firstColon = text.IndexOf(':');
        var lastColon = text.LastIndexOf(':');
        if (firstColon < 0 || lastColon <= firstColon)
        {
            throw new InvalidDataException("The BinHex payload is not enclosed by colon delimiters.");
        }

        var packed = DecodeBinHexSixBit(text.AsSpan(firstColon + 1, lastColon - firstColon - 1));
        var decoded = DecodeBinHexRunLength(packed);
        var offset = 0;

        var fileNameLength = ReadByte(decoded, ref offset, "file-name length");
        if (fileNameLength is < 1 or > 63)
        {
            throw new InvalidDataException("The BinHex file-name length is invalid.");
        }

        var fileNameBytes = ReadBytes(decoded, ref offset, fileNameLength, "file name");
        var fileName = Path.GetFileName(Encoding.Latin1.GetString(fileNameBytes));
        if (string.IsNullOrWhiteSpace(fileName)
            || fileName.IndexOfAny(new[] {'\r', '\n', '\0'}) >= 0
            || fileName.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
        {
            throw new InvalidDataException("The BinHex file name is unsafe.");
        }

        if (ReadByte(decoded, ref offset, "file-name terminator") != 0)
        {
            throw new InvalidDataException("The BinHex file-name terminator is invalid.");
        }
        var type = Encoding.ASCII.GetString(ReadBytes(decoded, ref offset, 4, "file type"));
        var creator = Encoding.ASCII.GetString(ReadBytes(decoded, ref offset, 4, "creator"));
        var flags = ReadUInt16(decoded, ref offset, "Finder flags");
        var dataLength = ReadUInt32(decoded, ref offset, "data-fork length");
        var resourceLength = ReadUInt32(decoded, ref offset, "resource-fork length");

        var headerLength = offset;
        var expectedHeaderCrc = ReadUInt16(decoded, ref offset, "header CRC");
        ValidateBinHexCrc(decoded.AsSpan(0, headerLength), expectedHeaderCrc, "header");

        if (dataLength > int.MaxValue || resourceLength > int.MaxValue)
        {
            throw new InvalidDataException("The BinHex fork length exceeds the supported file size.");
        }

        var dataFork = ReadBytes(decoded, ref offset, (int)dataLength, "data fork");
        var expectedDataCrc = ReadUInt16(decoded, ref offset, "data-fork CRC");
        ValidateBinHexCrc(dataFork, expectedDataCrc, "data fork");

        var resourceFork = ReadBytes(decoded, ref offset, (int)resourceLength, "resource fork");
        var expectedResourceCrc = ReadUInt16(decoded, ref offset, "resource-fork CRC");
        ValidateBinHexCrc(resourceFork, expectedResourceCrc, "resource fork");

        if (offset != decoded.Length)
        {
            throw new InvalidDataException("Unexpected bytes follow the BinHex resource fork.");
        }

        return new BinHexDecodedFile(fileName, dataFork, resourceFork, type, creator, flags);
    }

    public static string GetEmbeddedFileName(string text)
    {
        var begin = ReadLines(text).FirstOrDefault(line => line.StartsWith("begin ", StringComparison.OrdinalIgnoreCase));
        if (begin is null)
        {
            return null;
        }

        var parts = begin.Split(' ', 3, StringSplitOptions.RemoveEmptyEntries);
        return parts.Length == 3 ? Path.GetFileName(parts[2]) : null;
    }

    public static string GetMimeFileName(string text)
    {
        foreach (var line in ReadLines(text))
        {
            var marker = line.IndexOf("filename=", StringComparison.OrdinalIgnoreCase);
            if (marker < 0)
            {
                marker = line.IndexOf("name=", StringComparison.OrdinalIgnoreCase);
            }
            if (marker < 0)
            {
                continue;
            }

            var value = line[(marker + (line[marker] is 'f' or 'F' ? 9 : 5))..].Trim().Trim('"');
            return string.IsNullOrWhiteSpace(value) ? null : Path.GetFileName(value);
        }

        return null;
    }

    public static void EncodeMime(Stream data, TextWriter output, string fileName)
    {
        ArgumentNullException.ThrowIfNull(data);
        ArgumentNullException.ThrowIfNull(output);
        var safeName = Path.GetFileName(fileName);
        if (string.IsNullOrWhiteSpace(safeName) || safeName.IndexOfAny(new[] {'\r', '\n', '\0', '"'}) >= 0)
        {
            throw new ArgumentException("A safe file name is required.", nameof(fileName));
        }

        output.WriteLine("MIME-Version: 1.0");
        output.WriteLine($"Content-Type: application/octet-stream; name=\"{safeName}\"");
        output.WriteLine("Content-Transfer-Encoding: base64");
        output.WriteLine($"Content-Disposition: attachment; filename=\"{safeName}\"");
        output.WriteLine();

        var buffer = new byte[57];
        while (true)
        {
            var count = ReadUpTo(data, buffer, buffer.Length);
            if (count == 0)
            {
                return;
            }

            output.WriteLine(Convert.ToBase64String(buffer, 0, count));
        }
    }

    public static void EncodeUu(Stream data, TextWriter output, string fileName, int mode = 644) =>
        EncodeSixBit(data, output, fileName, mode, EncodeUuValue, EncodeUuLength, "`");

    public static void EncodeXx(Stream data, TextWriter output, string fileName, int mode = 644) =>
        EncodeSixBit(data, output, fileName, mode, value => XxAlphabet[value], value => XxAlphabet[value], "+");

    private static void EncodeSixBit(
        Stream data,
        TextWriter output,
        string fileName,
        int mode,
        Func<int, char> encodeValue,
        Func<int, char> encodeLength,
        string zeroLengthLine)
    {
        ArgumentNullException.ThrowIfNull(data);
        ArgumentNullException.ThrowIfNull(output);
        var safeName = Path.GetFileName(fileName);
        if (string.IsNullOrWhiteSpace(safeName) || safeName.IndexOfAny(new[] {'\r', '\n', '\0'}) >= 0)
        {
            throw new ArgumentException("A safe file name is required.", nameof(fileName));
        }

        output.WriteLine($"begin {mode} {safeName}");
        var buffer = new byte[45];
        while (true)
        {
            var count = ReadUpTo(data, buffer, buffer.Length);
            if (count == 0)
            {
                break;
            }

            var line = new StringBuilder(61).Append(encodeLength(count));
            for (var index = 0; index < count; index += 3)
            {
                var first = buffer[index];
                var second = index + 1 < count ? buffer[index + 1] : 0;
                var third = index + 2 < count ? buffer[index + 2] : 0;
                line.Append(encodeValue((first >> 2) & 0x3f));
                line.Append(encodeValue(((first << 4) | (second >> 4)) & 0x3f));
                line.Append(encodeValue(((second << 2) | (third >> 6)) & 0x3f));
                line.Append(encodeValue(third & 0x3f));
            }

            output.WriteLine(line);
        }

        output.WriteLine(zeroLengthLine);
        output.WriteLine("end");
    }

    private static int ReadUpTo(Stream stream, byte[] buffer, int count)
    {
        var total = 0;
        while (total < count)
        {
            var read = stream.Read(buffer, total, count - total);
            if (read == 0)
            {
                break;
            }

            total += read;
        }

        return total;
    }

    private static string EncodeSixBit(
        byte[] data,
        string fileName,
        int mode,
        Func<int, char> encodeValue,
        Func<int, char> encodeLength,
        string zeroLengthLine)
    {
        ArgumentNullException.ThrowIfNull(data);
        var safeName = Path.GetFileName(fileName);
        if (string.IsNullOrWhiteSpace(safeName) || safeName.IndexOfAny(new[] {'\r', '\n', '\0'}) >= 0)
        {
            throw new ArgumentException("A safe file name is required.", nameof(fileName));
        }

        var builder = new StringBuilder().Append("begin ").Append(mode).Append(' ').AppendLine(safeName);
        for (var offset = 0; offset < data.Length; offset += 45)
        {
            var count = Math.Min(45, data.Length - offset);
            builder.Append(encodeLength(count));
            for (var index = 0; index < count; index += 3)
            {
                var first = data[offset + index];
                var second = index + 1 < count ? data[offset + index + 1] : 0;
                var third = index + 2 < count ? data[offset + index + 2] : 0;
                builder.Append(encodeValue((first >> 2) & 0x3f));
                builder.Append(encodeValue(((first << 4) | (second >> 4)) & 0x3f));
                builder.Append(encodeValue(((second << 2) | (third >> 6)) & 0x3f));
                builder.Append(encodeValue(third & 0x3f));
            }

            builder.AppendLine();
        }

        return builder.AppendLine(zeroLengthLine).AppendLine("end").ToString();
    }

    private static byte[] DecodeSixBit(
        string text,
        Func<char, int> decodeValue,
        Func<char, int> decodeLength)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            throw new InvalidDataException("Encoded text is empty.");
        }

        using var reader = new StringReader(text);
        using var output = new MemoryStream();
        DecodeSixBit(reader, output, decodeValue, decodeLength);
        return output.ToArray();
    }

    private static void DecodeSixBit(
        TextReader input,
        Stream output,
        Func<char, int> decodeValue,
        Func<char, int> decodeLength)
    {
        ArgumentNullException.ThrowIfNull(input);
        ArgumentNullException.ThrowIfNull(output);

        var foundBegin = false;
        var foundEnd = false;
        var lineIndex = 0;
        while (input.ReadLine() is { } line)
        {
            lineIndex++;
            if (!foundBegin)
            {
                if (line.StartsWith("begin ", StringComparison.OrdinalIgnoreCase))
                {
                    foundBegin = true;
                }
                continue;
            }
            if (line.Equals("end", StringComparison.OrdinalIgnoreCase))
            {
                foundEnd = true;
                break;
            }

            if (line.Length == 0)
            {
                continue;
            }

            var byteCount = decodeLength(line[0]);
            if (byteCount == 0)
            {
                continue;
            }

            if (byteCount < 0 || byteCount > 45)
            {
                throw new InvalidDataException($"Invalid encoded line length at line {lineIndex}.");
            }

            var requiredCharacters = ((byteCount + 2) / 3) * 4;
            if (line.Length - 1 < requiredCharacters)
            {
                throw new InvalidDataException($"Truncated encoded data at line {lineIndex}.");
            }

            var written = 0;
            for (var index = 1; written < byteCount; index += 4)
            {
                var a = decodeValue(line[index]);
                var b = decodeValue(line[index + 1]);
                var c = decodeValue(line[index + 2]);
                var d = decodeValue(line[index + 3]);
                ValidateValues(a, b, c, d, lineIndex);
                output.WriteByte((byte)((a << 2) | (b >> 4)));
                written++;
                if (written < byteCount)
                {
                    output.WriteByte((byte)((b << 4) | (c >> 2)));
                    written++;
                }
                if (written < byteCount)
                {
                    output.WriteByte((byte)((c << 6) | d));
                    written++;
                }
            }
        }

        if (!foundBegin)
        {
            throw new InvalidDataException("The encoded file has no begin line.");
        }
        if (!foundEnd)
        {
            throw new InvalidDataException("The encoded file has no end line.");
        }
    }

    private static IEnumerable<string> ReadLines(string text)
    {
        using var reader = new StringReader(text);
        while (reader.ReadLine() is { } line)
        {
            yield return line;
        }
    }

    private static char EncodeUuValue(int value) => value == 0 ? '`' : (char)(value + 32);

    private static char EncodeUuLength(int value) => EncodeUuValue(value & 0x3f);

    private static int DecodeUuValue(char value) => value is '`' or ' ' ? 0 : (value - 32) & 0x3f;

    private static int DecodeXxValue(char value) => XxAlphabet.IndexOf(value);

    private static byte[] DecodeBinHexSixBit(ReadOnlySpan<char> payload)
    {
        using var output = new MemoryStream();
        var accumulator = 0;
        var bitCount = 0;
        foreach (var character in payload)
        {
            if (char.IsWhiteSpace(character))
            {
                continue;
            }

            var value = BinHexAlphabet.IndexOf(character);
            if (value < 0)
            {
                throw new InvalidDataException($"Invalid BinHex character U+{(int)character:X4}.");
            }

            accumulator = (accumulator << 6) | value;
            bitCount += 6;
            while (bitCount >= 8)
            {
                bitCount -= 8;
                output.WriteByte((byte)((accumulator >> bitCount) & 0xff));
            }

            accumulator &= bitCount == 0 ? 0 : (1 << bitCount) - 1;
        }

        return output.ToArray();
    }

    private static byte[] DecodeBinHexRunLength(byte[] data)
    {
        using var output = new MemoryStream();
        var previous = -1;
        for (var index = 0; index < data.Length; index++)
        {
            var value = data[index];
            if (value != 0x90)
            {
                output.WriteByte(value);
                previous = value;
                continue;
            }

            if (++index >= data.Length)
            {
                throw new InvalidDataException("The BinHex run-length sequence is truncated.");
            }

            var count = data[index];
            if (count == 0)
            {
                output.WriteByte(0x90);
                previous = 0x90;
                continue;
            }

            if (previous < 0)
            {
                throw new InvalidDataException("The BinHex stream starts with an invalid repeat sequence.");
            }

            for (var repeat = 1; repeat < count; repeat++)
            {
                output.WriteByte((byte)previous);
            }
        }

        return output.ToArray();
    }

    private static byte ReadByte(byte[] data, ref int offset, string field)
    {
        if (offset >= data.Length)
        {
            throw new InvalidDataException($"The BinHex {field} is truncated.");
        }

        return data[offset++];
    }

    private static byte[] ReadBytes(byte[] data, ref int offset, int count, string field)
    {
        if (count < 0 || offset > data.Length - count)
        {
            throw new InvalidDataException($"The BinHex {field} is truncated.");
        }

        var result = data.AsSpan(offset, count).ToArray();
        offset += count;
        return result;
    }

    private static ushort ReadUInt16(byte[] data, ref int offset, string field)
    {
        var bytes = ReadBytes(data, ref offset, 2, field);
        return (ushort)((bytes[0] << 8) | bytes[1]);
    }

    private static uint ReadUInt32(byte[] data, ref int offset, string field)
    {
        var bytes = ReadBytes(data, ref offset, 4, field);
        return ((uint)bytes[0] << 24) | ((uint)bytes[1] << 16) | ((uint)bytes[2] << 8) | bytes[3];
    }

    private static void ValidateBinHexCrc(ReadOnlySpan<byte> data, ushort expected, string field)
    {
        var actual = ComputeBinHexCrc(data);
        if (actual != expected)
        {
            throw new InvalidDataException(
                $"The BinHex {field} CRC is invalid (expected {expected:X4}, calculated {actual:X4}).");
        }
    }

    private static ushort ComputeBinHexCrc(ReadOnlySpan<byte> data)
    {
        ushort crc = 0;
        foreach (var value in data)
        {
            crc ^= (ushort)(value << 8);
            for (var bit = 0; bit < 8; bit++)
            {
                crc = (ushort)((crc & 0x8000) != 0 ? (crc << 1) ^ 0x1021 : crc << 1);
            }
        }

        return crc;
    }

    private static void ValidateValues(int a, int b, int c, int d, int lineNumber)
    {
        if (a < 0 || b < 0 || c < 0 || d < 0)
        {
            throw new InvalidDataException($"Invalid encoded character at line {lineNumber}.");
        }
    }
}

public sealed record BinHexDecodedFile(
    string FileName,
    byte[] DataFork,
    byte[] ResourceFork,
    string Type,
    string Creator,
    ushort FinderFlags);
