using ReactiveUI.Reactive;

namespace RikerCommander.ViewModels.Implementations.Dialogs;

public enum DirectorySynchronizationMode
{
    Preview,
    LeftToRight,
    RightToLeft,
    NewerWins
}

public enum DirectorySynchronizationAction
{
    None,
    CopyLeftToRight,
    CopyRightToLeft,
    DeleteLeft,
    DeleteRight,
    Conflict
}

public sealed class DirectorySynchronizationItem : ViewModelBase
{
    private bool _isSelected;
    private string _result = string.Empty;

    public string RelativePath { get; }

    public string LeftDescription { get; }

    public string RightDescription { get; }

    public DirectorySynchronizationAction Action { get; }

    public string ActionDescription => Action switch
    {
        DirectorySynchronizationAction.CopyLeftToRight => "Left → Right",
        DirectorySynchronizationAction.CopyRightToLeft => "Right → Left",
        DirectorySynchronizationAction.DeleteLeft => "Delete left",
        DirectorySynchronizationAction.DeleteRight => "Delete right",
        DirectorySynchronizationAction.Conflict => "Conflict",
        _ => "No action"
    };

    public bool IsActionable => Action is not (DirectorySynchronizationAction.None or DirectorySynchronizationAction.Conflict);

    public bool IsSelected
    {
        get => _isSelected;
        set => this.RaiseAndSetIfChanged(ref _isSelected, value && IsActionable);
    }

    public string Result
    {
        get => _result;
        set => this.RaiseAndSetIfChanged(ref _result, value);
    }

    public DirectorySynchronizationItem(
        string relativePath,
        string leftDescription,
        string rightDescription,
        DirectorySynchronizationAction action)
    {
        RelativePath = relativePath;
        LeftDescription = leftDescription;
        RightDescription = rightDescription;
        Action = action;
        _isSelected = IsActionable;
    }
}
