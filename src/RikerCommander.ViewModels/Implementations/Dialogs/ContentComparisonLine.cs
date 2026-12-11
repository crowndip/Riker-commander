using System;
using ReactiveUI.Reactive;

namespace RikerCommander.ViewModels.Implementations.Dialogs;

public sealed class ContentComparisonLine : ViewModelBase
{
    private string _leftText;
    private string _rightText;

    public int Number { get; }

    public string LeftText
    {
        get => _leftText;
        set
        {
            this.RaiseAndSetIfChanged(ref _leftText, value);
            this.RaisePropertyChanged(nameof(Status));
            this.RaisePropertyChanged(nameof(IsDifferent));
        }
    }

    public string RightText
    {
        get => _rightText;
        set
        {
            this.RaiseAndSetIfChanged(ref _rightText, value);
            this.RaisePropertyChanged(nameof(Status));
            this.RaisePropertyChanged(nameof(IsDifferent));
        }
    }

    public bool IsDifferent => !string.Equals(LeftText, RightText, StringComparison.Ordinal);

    public string Status => LeftText is null
        ? "Right only"
        : RightText is null
            ? "Left only"
            : IsDifferent ? "Changed" : "Equal";

    public ContentComparisonLine(int number, string leftText, string rightText)
    {
        Number = number;
        _leftText = leftText;
        _rightText = rightText;
    }
}
