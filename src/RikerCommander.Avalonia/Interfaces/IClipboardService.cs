using System.Collections.Generic;
using System.Threading.Tasks;

namespace RikerCommander.Avalonia.Interfaces;

public interface IClipboardService
{
    Task<string> GetTextAsync();

    Task<IReadOnlyList<string>> GetFilesAsync();

    Task SetTextAsync(string text);

    Task SetFilesAsync(IReadOnlyList<string> files);

    /// <summary>Places files on the clipboard with an explicit drop effect (Explorer-compatible).</summary>
    /// <returns>False when nothing could be placed on the clipboard.</returns>
    Task<bool> SetFilesAsync(IReadOnlyList<string> files, ClipboardDropEffect effect);

    Task<ClipboardFilesSnapshot> GetFilesSnapshotAsync();

    /// <summary>Clears the clipboard only if it still holds the contents described by <paramref name="expected"/>.</summary>
    Task<bool> ClearIfUnchangedAsync(ClipboardFilesSnapshot expected);
}