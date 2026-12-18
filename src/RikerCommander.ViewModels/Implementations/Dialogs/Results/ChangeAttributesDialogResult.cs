using RikerCommander.ViewModels.Services;

namespace RikerCommander.ViewModels.Implementations.Dialogs.Results;

public sealed class ChangeAttributesDialogResult : DialogResultBase
{
    public string Report { get; }
    public int ChangedCount { get; }

    public ChangeAttributesDialogResult(string report, int changedCount)
    {
        Report = report;
        ChangedCount = changedCount;
    }
}
