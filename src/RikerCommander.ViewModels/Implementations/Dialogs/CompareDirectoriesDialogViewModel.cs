using System.Windows.Input;
using RikerCommander.ViewModels.Implementations.Dialogs.Results;
using ReactiveUI.Reactive;
using ReactiveUI.SourceGenerators;

namespace RikerCommander.ViewModels.Implementations.Dialogs;

public sealed partial class CompareDirectoriesDialogViewModel : DialogViewModelBase<CompareDirectoriesDialogResult>
{
    [Reactive] private bool _compareFileSizes = true;
    [Reactive] private bool _compareFileTimes = true;
    [Reactive] private bool _compareFileContents;
    [Reactive] private bool _caseSensitiveNames;
    [Reactive] private bool _compareSubdirectories;
    private double _timestampToleranceSeconds = 2;

    public double TimestampToleranceSeconds
    {
        get => _timestampToleranceSeconds;
        set => this.RaiseAndSetIfChanged(ref _timestampToleranceSeconds, value);
    }

    public System.Collections.Generic.IReadOnlyList<double> TimestampToleranceOptions { get; } =
        new[] {0d, 1d, 2d, 5d, 10d};

    public ICommand CompareCommand { get; }

    public CompareDirectoriesDialogViewModel()
    {
        CompareCommand = ReactiveCommand.Create(() =>
            Close(new CompareDirectoriesDialogResult(
                CompareFileSizes, CaseSensitiveNames, CompareFileTimes, CompareFileContents,
                TimestampToleranceSeconds, CompareSubdirectories)));
    }
}
