using System.Collections.Generic;
using RikerCommander.ViewModels.Services;

namespace RikerCommander.ViewModels.Implementations.Dialogs.Results;

public sealed class MultiRenameDialogResult : DialogResultBase
{
    public MultiRenameDialogResult(int renamed, IReadOnlyList<string> errors)
    {
        Renamed = renamed;
        Errors = errors;
    }

    public int Renamed { get; }

    public IReadOnlyList<string> Errors { get; }

    public bool Succeeded => Errors is not null && Errors.Count == 0;
}
