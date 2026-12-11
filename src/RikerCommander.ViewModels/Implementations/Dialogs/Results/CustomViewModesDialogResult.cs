using System.Collections.Generic;
using RikerCommander.ViewModels.Services;

namespace RikerCommander.ViewModels.Implementations.Dialogs.Results;

public sealed class CustomViewModesDialogResult : DialogResultBase
{
    public string Name { get; }
    public IReadOnlyList<string> Columns { get; }

    public CustomViewModesDialogResult(string name, IReadOnlyList<string> columns)
    {
        Name = name;
        Columns = columns;
    }
}
