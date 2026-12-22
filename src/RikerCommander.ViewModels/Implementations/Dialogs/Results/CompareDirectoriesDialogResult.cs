using RikerCommander.ViewModels.Services;

namespace RikerCommander.ViewModels.Implementations.Dialogs.Results;

public sealed class CompareDirectoriesDialogResult : DialogResultBase
{
    public bool CompareFileSizes { get; }
    public bool CompareFileTimes { get; }
    public bool CompareFileContents { get; }
    public bool CaseSensitiveNames { get; }
    public bool CompareSubdirectories { get; }
    public double TimestampToleranceSeconds { get; }

    public CompareDirectoriesDialogResult(
        bool compareFileSizes, bool caseSensitiveNames, bool compareFileTimes = true,
        bool compareFileContents = false, double timestampToleranceSeconds = 2,
        bool compareSubdirectories = false)
    {
        if (double.IsNaN(timestampToleranceSeconds) || double.IsInfinity(timestampToleranceSeconds) ||
            timestampToleranceSeconds < 0)
        {
            throw new System.ArgumentOutOfRangeException(nameof(timestampToleranceSeconds));
        }

        CompareFileSizes = compareFileSizes;
        CompareFileTimes = compareFileTimes;
        CompareFileContents = compareFileContents;
        CaseSensitiveNames = caseSensitiveNames;
        CompareSubdirectories = compareSubdirectories;
        TimestampToleranceSeconds = timestampToleranceSeconds;
    }
}
