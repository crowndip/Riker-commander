using RikerCommander.ViewModels.Services;

namespace RikerCommander.ViewModels.Implementations.Dialogs.Results;

public sealed class CompareDirectoriesDialogResult : DialogResultBase
{
    public bool CompareFileSizes { get; }
    public bool CaseSensitiveNames { get; }

    public CompareDirectoriesDialogResult(bool compareFileSizes, bool caseSensitiveNames)
    {
        CompareFileSizes = compareFileSizes;
        CaseSensitiveNames = caseSensitiveNames;
    }
}
