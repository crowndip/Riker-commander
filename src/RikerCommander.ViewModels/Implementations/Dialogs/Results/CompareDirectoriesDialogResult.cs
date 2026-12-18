using RikerCommander.ViewModels.Services;

namespace RikerCommander.ViewModels.Implementations.Dialogs.Results;

public sealed class CompareDirectoriesDialogResult : DialogResultBase
{
    public bool CompareFileSizes { get; }
    public bool CompareFileTimes { get; }
    public bool CaseSensitiveNames { get; }

    public CompareDirectoriesDialogResult(bool compareFileSizes, bool caseSensitiveNames, bool compareFileTimes = true)
    {
        CompareFileSizes = compareFileSizes;
        CompareFileTimes = compareFileTimes;
        CaseSensitiveNames = caseSensitiveNames;
    }
}
