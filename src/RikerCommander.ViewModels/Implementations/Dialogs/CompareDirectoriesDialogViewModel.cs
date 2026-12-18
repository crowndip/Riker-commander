using System.Windows.Input;
using RikerCommander.ViewModels.Implementations.Dialogs.Results;
using ReactiveUI.Reactive;
using ReactiveUI.SourceGenerators;

namespace RikerCommander.ViewModels.Implementations.Dialogs;

public sealed partial class CompareDirectoriesDialogViewModel : DialogViewModelBase<CompareDirectoriesDialogResult>
{
    [Reactive] private bool _compareFileSizes = true;
    [Reactive] private bool _compareFileTimes = true;
    [Reactive] private bool _caseSensitiveNames;

    public ICommand CompareCommand { get; }

    public CompareDirectoriesDialogViewModel()
    {
        CompareCommand = ReactiveCommand.Create(() =>
            Close(new CompareDirectoriesDialogResult(CompareFileSizes, CaseSensitiveNames, CompareFileTimes)));
    }
}
