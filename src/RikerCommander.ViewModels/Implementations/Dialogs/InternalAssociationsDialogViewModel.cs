using System;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Input;
using RikerCommander.ViewModels.Implementations.Dialogs.NavigationParameters;
using RikerCommander.ViewModels.Services;
using RikerCommander.ViewModels.Services.Interfaces;
using ReactiveUI.Reactive;
using ReactiveUI.SourceGenerators;

namespace RikerCommander.ViewModels.Implementations.Dialogs;

public sealed partial class InternalAssociationRuleViewModel : ViewModelBase
{
    [Reactive] private string _pattern;

    [Reactive] private string _executable;

    private string _arguments;

    public string Arguments
    {
        get => _arguments;
        set => this.RaiseAndSetIfChanged(ref _arguments, value);
    }

    public InternalAssociationRuleViewModel(string pattern = "*.*", string executable = "", string arguments = "")
    {
        Pattern = pattern;
        Executable = executable;
        Arguments = arguments;
    }
}

/// <summary>
/// Visual editor for RikerCommander's ordered internal file associations.
/// </summary>
public sealed partial class InternalAssociationsDialogViewModel :
    ParameterizedDialogViewModelBase<DialogResultBase, InternalAssociationsNavigationParameter>
{
    private readonly ISystemDialogService _systemDialogService;
    private string _configurationPath;

    public ObservableCollection<InternalAssociationRuleViewModel> Rules { get; } = new();

    [Reactive] private InternalAssociationRuleViewModel _selectedRule;

    [Reactive] private string _statusMessage;

    public ICommand AddCommand { get; }
    public ICommand RemoveCommand { get; }
    public ICommand MoveUpCommand { get; }
    public ICommand MoveDownCommand { get; }
    public ICommand BrowseCommand { get; }
    public ICommand SaveCommand { get; }

    public InternalAssociationsDialogViewModel(ISystemDialogService systemDialogService)
    {
        _systemDialogService = systemDialogService;
        AddCommand = ReactiveCommand.Create(AddRule);
        RemoveCommand = ReactiveCommand.Create(RemoveRule);
        MoveUpCommand = ReactiveCommand.Create(() => MoveSelected(-1));
        MoveDownCommand = ReactiveCommand.Create(() => MoveSelected(1));
        BrowseCommand = ReactiveCommand.CreateFromTask(BrowseAsync);
        SaveCommand = ReactiveCommand.Create(SaveAndClose);
    }

    public override void Activate(InternalAssociationsNavigationParameter parameter)
    {
        _configurationPath = parameter.ConfigurationPath;
        Rules.Clear();
        try
        {
            foreach (var rule in InternalAssociationConfiguration.Load(_configurationPath))
            {
                Rules.Add(new InternalAssociationRuleViewModel(rule.Pattern, rule.Executable, rule.Arguments));
            }

            StatusMessage = Rules.Count == 0
                ? "No internal associations are configured. Add a wildcard rule to begin."
                : $"Loaded {Rules.Count} ordered association rule(s).";
        }
        catch (Exception exception)
        {
            StatusMessage = $"Unable to read the association file: {exception.Message}";
        }

        SelectedRule = Rules.FirstOrDefault();
    }

    public bool SaveConfiguration()
    {
        try
        {
            var rules = Rules
                .Select(rule => new InternalAssociationRule(rule.Pattern, rule.Executable, rule.Arguments))
                .ToArray();
            InternalAssociationConfiguration.Save(_configurationPath, rules);
            StatusMessage = $"Saved {rules.Length} ordered association rule(s).";
            return true;
        }
        catch (Exception exception)
        {
            StatusMessage = exception.Message;
            return false;
        }
    }

    private void AddRule()
    {
        var rule = new InternalAssociationRuleViewModel();
        Rules.Add(rule);
        SelectedRule = rule;
        StatusMessage = "Enter a wildcard and select the application that should open matching files.";
    }

    private void RemoveRule()
    {
        if (SelectedRule is null)
        {
            return;
        }

        var index = Rules.IndexOf(SelectedRule);
        Rules.Remove(SelectedRule);
        SelectedRule = Rules.Count == 0 ? null : Rules[Math.Min(index, Rules.Count - 1)];
    }

    private void MoveSelected(int offset)
    {
        if (SelectedRule is null)
        {
            return;
        }

        var oldIndex = Rules.IndexOf(SelectedRule);
        var newIndex = oldIndex + offset;
        if (oldIndex < 0 || newIndex < 0 || newIndex >= Rules.Count)
        {
            return;
        }

        Rules.Move(oldIndex, newIndex);
        StatusMessage = "Rules are evaluated from top to bottom; the first wildcard match wins.";
    }

    private async Task BrowseAsync()
    {
        if (SelectedRule is null || _systemDialogService is null)
        {
            return;
        }

        var executable = await _systemDialogService.OpenFileAsync(SelectedRule.Executable);
        if (!string.IsNullOrWhiteSpace(executable))
        {
            SelectedRule.Executable = executable;
        }
    }

    private void SaveAndClose()
    {
        if (SaveConfiguration())
        {
            Close(new DialogResultBase());
        }
    }
}
