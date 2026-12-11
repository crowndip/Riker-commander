namespace RikerCommander.Services.Abstractions.Models.Enums;

/// <summary>
/// Initial answer applied when a copy or move meets an existing destination file.
/// <see cref="Ask"/> keeps the interactive per-file prompt.
/// </summary>
public enum TransferConflictPolicy : byte
{
    Ask,
    Skip,
    Overwrite,
    OverwriteIfOlder
}
