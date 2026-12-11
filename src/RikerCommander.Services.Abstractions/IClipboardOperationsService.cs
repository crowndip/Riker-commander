using System.Collections.Generic;
using System.Threading.Tasks;

namespace RikerCommander.Services.Abstractions;

public interface IClipboardOperationsService
{
    Task CopyFilesAsync(IReadOnlyList<string> files);

    /// <returns>False when the files could not be placed on the clipboard.</returns>
    Task<bool> CutFilesAsync(IReadOnlyList<string> files);

    /// <returns>True when the files were copied or moved successfully.</returns>
    Task<bool> PasteFilesAsync(string destinationDirectory);

    Task<bool> CanPasteAsync();
}