using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Input;
using RikerCommander.ViewModels.Implementations.Dialogs.NavigationParameters;
using RikerCommander.ViewModels.Implementations.Dialogs.Results;
using RikerCommander.ViewModels.Services.Interfaces;
using ReactiveUI.Reactive;
using ReactiveUI.SourceGenerators;

namespace RikerCommander.ViewModels.Implementations.Dialogs;

public sealed partial class CustomViewModeRuleViewModel : ViewModelBase
{
    [Reactive] private string _name;
    [Reactive] private string _directoryMask;
    [Reactive] private bool _showExtension;
    [Reactive] private bool _showSize;
    [Reactive] private bool _showDate;
    [Reactive] private bool _showComment;

    public CustomViewModeRuleViewModel(
        string name = "New mode",
        IEnumerable<string> columns = null,
        string directoryMask = "")
    {
        var selected = (columns ?? new[] {"extension", "size", "date"})
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        Name = name;
        DirectoryMask = directoryMask;
        ShowExtension = selected.Contains("extension");
        ShowSize = selected.Contains("size");
        ShowDate = selected.Contains("date");
        ShowComment = selected.Contains("comment");
    }

    public IReadOnlyList<string> GetColumns()
    {
        var columns = new List<string>();
        if (ShowExtension) columns.Add("extension");
        if (ShowSize) columns.Add("size");
        if (ShowDate) columns.Add("date");
        if (ShowComment) columns.Add("comment");
        return columns;
    }
}

/// <summary>
/// Visual editor and chooser for named custom panel modes. Optional directory masks
/// are persisted for automatic switching whenever a panel navigates.
/// </summary>
public sealed partial class CustomViewModesDialogViewModel :
    ParameterizedDialogViewModelBase<CustomViewModesDialogResult, CustomViewModesNavigationParameter>
{
    private readonly ISystemDialogService _systemDialogService;
    private string _configurationPath;
    private string _currentDirectory;

    public ObservableCollection<CustomViewModeRuleViewModel> Modes { get; } = new();

    [Reactive] private CustomViewModeRuleViewModel _selectedMode;

    [Reactive] private string _statusMessage;

    public ICommand AddCommand { get; }
    public ICommand RemoveCommand { get; }
    public ICommand MoveUpCommand { get; }
    public ICommand MoveDownCommand { get; }
    public ICommand BrowseDirectoryCommand { get; }
    public ICommand SaveCommand { get; }
    public ICommand ApplyCommand { get; }

    public CustomViewModesDialogViewModel(ISystemDialogService systemDialogService)
    {
        _systemDialogService = systemDialogService;
        AddCommand = ReactiveCommand.Create(AddMode);
        RemoveCommand = ReactiveCommand.Create(RemoveMode);
        MoveUpCommand = ReactiveCommand.Create(() => MoveSelected(-1));
        MoveDownCommand = ReactiveCommand.Create(() => MoveSelected(1));
        BrowseDirectoryCommand = ReactiveCommand.CreateFromTask(BrowseDirectoryAsync);
        SaveCommand = ReactiveCommand.Create(SaveConfiguration);
        ApplyCommand = ReactiveCommand.Create(SaveAndApply);
    }

    public override void Activate(CustomViewModesNavigationParameter parameter)
    {
        _configurationPath = parameter.ConfigurationPath;
        _currentDirectory = parameter.CurrentDirectory;
        Modes.Clear();

        try
        {
            var definitions = CustomViewModeConfiguration.Load(_configurationPath);
            if (definitions.Count == 0)
            {
                definitions = new[]
                {
                    new CustomViewModeDefinition("compact", new[] {"extension", "size"}),
                    new CustomViewModeDefinition("review", new[] {"date", "comment"})
                };
            }

            foreach (var definition in definitions)
            {
                Modes.Add(new CustomViewModeRuleViewModel(
                    definition.Name, definition.Columns, definition.DirectoryMask));
            }

            var automatic = CustomViewModeConfiguration.FindAutomaticMode(definitions, _currentDirectory);
            SelectedMode = automatic is null
                ? Modes.FirstOrDefault()
                : Modes.First(mode => string.Equals(mode.Name, automatic.Name, StringComparison.OrdinalIgnoreCase));
            StatusMessage = automatic is null
                ? "Select a named mode to apply, or add a directory mask for automatic switching."
                : $"'{automatic.Name}' matches the current directory.";
        }
        catch (Exception exception)
        {
            StatusMessage = $"Unable to read the custom view modes: {exception.Message}";
        }
    }

    public bool SaveConfiguration()
    {
        try
        {
            var definitions = GetDefinitions();
            CustomViewModeConfiguration.Save(_configurationPath, definitions);
            StatusMessage = $"Saved {definitions.Length} custom view mode(s).";
            return true;
        }
        catch (Exception exception)
        {
            StatusMessage = exception.Message;
            return false;
        }
    }

    private CustomViewModeDefinition[] GetDefinitions() => Modes
        .Select(mode => new CustomViewModeDefinition(mode.Name, mode.GetColumns(), mode.DirectoryMask))
        .ToArray();

    private void AddMode()
    {
        var baseName = "New mode";
        var name = baseName;
        for (var index = 2; Modes.Any(mode => string.Equals(mode.Name, name, StringComparison.OrdinalIgnoreCase)); index++)
        {
            name = $"{baseName} {index}";
        }

        var mode = new CustomViewModeRuleViewModel(name);
        Modes.Add(mode);
        SelectedMode = mode;
    }

    private void RemoveMode()
    {
        if (SelectedMode is null)
        {
            return;
        }

        var index = Modes.IndexOf(SelectedMode);
        Modes.Remove(SelectedMode);
        SelectedMode = Modes.Count == 0 ? null : Modes[Math.Min(index, Modes.Count - 1)];
    }

    private void MoveSelected(int offset)
    {
        if (SelectedMode is null)
        {
            return;
        }

        var oldIndex = Modes.IndexOf(SelectedMode);
        var newIndex = oldIndex + offset;
        if (oldIndex < 0 || newIndex < 0 || newIndex >= Modes.Count)
        {
            return;
        }

        Modes.Move(oldIndex, newIndex);
        StatusMessage = "Automatic directory masks are evaluated from top to bottom.";
    }

    private async Task BrowseDirectoryAsync()
    {
        if (SelectedMode is null || _systemDialogService is null)
        {
            return;
        }

        var directory = await _systemDialogService.GetDirectoryAsync(_currentDirectory);
        if (!string.IsNullOrWhiteSpace(directory))
        {
            SelectedMode.DirectoryMask = $"{directory};{Path.Combine(directory, "*")}";
        }
    }

    private void SaveAndApply()
    {
        if (SelectedMode is null)
        {
            StatusMessage = "Select a view mode to apply.";
            return;
        }

        if (!SaveConfiguration())
        {
            return;
        }

        Close(new CustomViewModesDialogResult(SelectedMode.Name, SelectedMode.GetColumns()));
    }
}
