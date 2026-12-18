using System.Windows.Input;
using RikerCommander.ViewModels.Implementations.Dialogs.NavigationParameters;
using RikerCommander.ViewModels.Implementations.Dialogs.Results;
using ReactiveUI.Binding.Reactive;
using ReactiveUI.Reactive;
using ReactiveUI.SourceGenerators;

namespace RikerCommander.ViewModels.Implementations.Dialogs;

/// <summary>
/// Reusable Total Commander-style value prompt for masks, URLs and numeric options.
/// </summary>
public sealed partial class TextInputDialogViewModel : ParameterizedDialogViewModelBase<TextInputDialogResult, TextInputNavigationParameter>
{
    [Reactive] private string _title;

    [Reactive] private string _prompt;

    [Reactive] private string _text;
    [Reactive] private bool _showSelectionOptions;
    [Reactive] private bool _includeDirectories;
    [Reactive] private bool _caseSensitive;
    [Reactive] private bool _allowEmpty;
    [Reactive] private double _dialogHeight = 210;

    public ICommand ConfirmCommand { get; }

    public TextInputDialogViewModel()
    {
        var canConfirm = this.WhenAnyValue(x => x.Text, x => x.AllowEmpty,
            (value, allowEmpty) => allowEmpty || !string.IsNullOrWhiteSpace(value));
        ConfirmCommand = ReactiveCommand.Create(() => Close(new TextInputDialogResult(Text.Trim(), IncludeDirectories, CaseSensitive)), canConfirm);
    }

    public override void Activate(TextInputNavigationParameter parameter)
    {
        Title = parameter.Title;
        Prompt = parameter.Prompt;
        Text = parameter.InitialValue;
        ShowSelectionOptions = parameter.ShowSelectionOptions;
        IncludeDirectories = parameter.IncludeDirectories;
        CaseSensitive = parameter.CaseSensitive;
        AllowEmpty = parameter.AllowEmpty;
        DialogHeight = ShowSelectionOptions ? 260 : 210;
    }
}
