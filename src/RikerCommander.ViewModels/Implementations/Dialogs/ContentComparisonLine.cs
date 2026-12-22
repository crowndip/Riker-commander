using System;
using ReactiveUI.Reactive;

namespace RikerCommander.ViewModels.Implementations.Dialogs;

public sealed class ContentComparisonLine : ViewModelBase
{
    private string _leftText;
    private string _rightText;
    private bool _ignoreCase;
    private bool _ignoreWhitespace;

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

    public bool IgnoreCase
    {
        get => _ignoreCase;
        set
        {
            if (this.RaiseAndSetIfChanged(ref _ignoreCase, value))
            {
                RaiseDifferenceChanged();
            }
        }
    }

    public bool IgnoreWhitespace
    {
        get => _ignoreWhitespace;
        set
        {
            if (this.RaiseAndSetIfChanged(ref _ignoreWhitespace, value))
            {
                RaiseDifferenceChanged();
            }
        }
    }

    public bool IsDifferent => !AreEquivalent(LeftText, RightText);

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

    private bool AreEquivalent(string left, string right)
    {
        if (left is null || right is null)
        {
            return left is null && right is null;
        }

        var leftIndex = 0;
        var rightIndex = 0;
        while (true)
        {
            if (IgnoreWhitespace)
            {
                while (leftIndex < left.Length && char.IsWhiteSpace(left[leftIndex]))
                {
                    leftIndex++;
                }

                while (rightIndex < right.Length && char.IsWhiteSpace(right[rightIndex]))
                {
                    rightIndex++;
                }
            }

            if (leftIndex >= left.Length || rightIndex >= right.Length)
            {
                return leftIndex == left.Length && rightIndex == right.Length;
            }

            var equal = IgnoreCase
                ? string.Compare(left, leftIndex, right, rightIndex, 1, StringComparison.OrdinalIgnoreCase) == 0
                : left[leftIndex] == right[rightIndex];
            if (!equal)
            {
                return false;
            }

            leftIndex++;
            rightIndex++;
        }
    }

    private void RaiseDifferenceChanged()
    {
        this.RaisePropertyChanged(nameof(Status));
        this.RaisePropertyChanged(nameof(IsDifferent));
    }
}
