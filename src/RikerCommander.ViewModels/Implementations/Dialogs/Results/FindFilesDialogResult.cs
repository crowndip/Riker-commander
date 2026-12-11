using System;
using System.Collections.Generic;
using RikerCommander.ViewModels.Services;

namespace RikerCommander.ViewModels.Implementations.Dialogs.Results;

public enum FindFilesAction
{
    None,

    /// <summary>Open the source pane on the folder containing <see cref="FindFilesDialogResult.Path"/> and select it.</summary>
    GoToPath,

    /// <summary>List <see cref="FindFilesDialogResult.Paths"/> in the source pane.</summary>
    ShowResultsInPane,

    /// <summary>Show <see cref="FindFilesDialogResult.Path"/> in the read-only viewer, then return to the dialog.</summary>
    ViewFile
}

public sealed class FindFilesDialogResult : DialogResultBase
{
    public FindFilesAction Action { get; init; }

    public string Path { get; init; }

    public IReadOnlyList<string> Paths { get; init; } = Array.Empty<string>();

    public string SearchRoot { get; init; }

    /// <summary>Removes the temporary read-only preview used for an archive entry; call after viewing.</summary>
    public Action CleanupPreview { get; init; }
}
