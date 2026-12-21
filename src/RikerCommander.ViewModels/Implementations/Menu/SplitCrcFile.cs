using System;
using System.Globalization;
using System.IO;
using System.Threading.Tasks;

namespace RikerCommander.ViewModels.Implementations.Menu;

/// <summary>Total Commander style .crc companion file (filename=, size=, crc32=) for split files.</summary>
public sealed record SplitCrcInfo(string FileName, long Size, uint Crc32, int PartCount = 0)
{
    private static readonly uint[] Table = CreateTable();

    public static async Task<uint> ComputeCrc32Async(string path)
    {
        var crc = 0xFFFFFFFFu;
        var buffer = new byte[1024 * 1024];
        await using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, buffer.Length, true);
        int read;
        while ((read = await stream.ReadAsync(buffer, 0, buffer.Length)) > 0)
        {
            for (var index = 0; index < read; index++)
            {
                crc = Table[(crc ^ buffer[index]) & 0xFF] ^ (crc >> 8);
            }
        }

        return ~crc;
    }

    public string Serialize() =>
        $"filename={FileName}\nsize={Size.ToString(CultureInfo.InvariantCulture)}\ncrc32={Crc32:X8}\n" +
        (PartCount > 0 ? $"parts={PartCount.ToString(CultureInfo.InvariantCulture)}\n" : string.Empty);

    public static bool TryParse(string text, out SplitCrcInfo info)
    {
        info = null;
        string name = null;
        long? size = null;
        uint? crc = null;
        int? partCount = null;
        var malformed = false;
        var seenKeys = new System.Collections.Generic.HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var line in (text ?? string.Empty).Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            var separator = line.IndexOf('=');
            if (separator <= 0) continue;
            var key = line[..separator].Trim().ToLowerInvariant();
            var value = line[(separator + 1)..].Trim();
            if (!seenKeys.Add(key))
            {
                malformed = true;
                continue;
            }

            switch (key)
            {
                case "filename" when value.Length > 0 && !value.Contains('/') && !value.Contains('\\'):
                    name = value; break;
                case "size" when long.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out var parsedSize) && parsedSize >= 0:
                    size = parsedSize; break;
                case "crc32" when value.Length == 8 && uint.TryParse(value, NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out var parsedCrc):
                    crc = parsedCrc; break;
                case "parts" when int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out var parsedParts) && parsedParts is >= 1 and <= 999:
                    partCount = parsedParts; break;
                case "filename":
                case "size":
                case "crc32":
                case "parts":
                    malformed = true; break;
            }
        }

        if (malformed || name is null || size is null || crc is null) return false;
        info = new SplitCrcInfo(name, size.Value, crc.Value, partCount ?? 0);
        return true;
    }

    private static uint[] CreateTable()
    {
        var table = new uint[256];
        for (uint index = 0; index < 256; index++)
        {
            var value = index;
            for (var bit = 0; bit < 8; bit++)
            {
                value = (value & 1) != 0 ? 0xEDB88320u ^ (value >> 1) : value >> 1;
            }

            table[index] = value;
        }

        return table;
    }
}
