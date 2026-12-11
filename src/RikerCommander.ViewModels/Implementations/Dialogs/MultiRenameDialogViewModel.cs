using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Windows.Input;
using RikerCommander.Services.Abstractions;
using RikerCommander.Services.Abstractions.Models.MultiRename;
using RikerCommander.ViewModels.Implementations.Dialogs.NavigationParameters;
using RikerCommander.ViewModels.Implementations.Dialogs.Results;
using ReactiveUI.Binding.Reactive;
using ReactiveUI.Reactive;

namespace RikerCommander.ViewModels.Implementations.Dialogs;

/// <summary>
/// Provides a live, independently validated preview for a batch rename. The
/// service owns all filesystem planning and execution; the dialog only maps UI
/// inputs to a rule and presents the resulting plan.
/// </summary>
public sealed class MultiRenameDialogViewModel :
    ParameterizedDialogViewModelBase<MultiRenameDialogResult, MultiRenameNavigationParameter>
{
    private readonly IMultiRenameService _multiRenameService;
    private readonly IMultiRenamePresetService _presetService;
    private IReadOnlyList<MultiRenameItem> _items = Array.Empty<MultiRenameItem>();
    private string _namePattern = "[N]";
    private string _extensionPattern = "[E]";
    private string _searchFor = string.Empty;
    private string _replaceWith = string.Empty;
    private bool _useRegex;
    private bool _caseSensitive;
    private MultiRenameCase _selectedCase = MultiRenameCase.Unchanged;
    private int _counterStart = 1;
    private int _counterStep = 1;
    private int _counterDigits = 1;
    private MultiRenameSort _selectedSort = MultiRenameSort.Original;
    private bool _sortDescending;
    private string _selectedPreset;
    private string _presetName = string.Empty;
    private string _errorSummary = string.Empty;
    private bool _canApply;
    private bool _canUndo;

    public MultiRenameDialogViewModel(
        IMultiRenameService multiRenameService,
        IMultiRenamePresetService presetService)
    {
        _multiRenameService = multiRenameService;
        _presetService = presetService;
        PreviewItems = new ObservableCollection<MultiRenamePreview>();
        PresetNames = new ObservableCollection<string>();
        CaseOptions = Enum.GetValues(typeof(MultiRenameCase)).Cast<MultiRenameCase>().ToArray();
        SortOptions = Enum.GetValues(typeof(MultiRenameSort)).Cast<MultiRenameSort>().ToArray();

        var canApply = this.WhenAnyValue(viewModel => viewModel.CanApply);
        ApplyCommand = ReactiveCommand.Create(Apply, canApply);
        var canUndo = this.WhenAnyValue(viewModel => viewModel.CanUndo);
        UndoCommand = ReactiveCommand.Create(Undo, canUndo);
        IncludeAllCommand = ReactiveCommand.Create(() => SetAllIncluded(true));
        IncludeNoneCommand = ReactiveCommand.Create(() => SetAllIncluded(false));
        SavePresetCommand = ReactiveCommand.Create(SavePreset);
        LoadPresetCommand = ReactiveCommand.Create(LoadPreset);
        DeletePresetCommand = ReactiveCommand.Create(DeletePreset);
    }

    public ObservableCollection<MultiRenamePreview> PreviewItems { get; }

    public ObservableCollection<string> PresetNames { get; }

    public IReadOnlyList<MultiRenameCase> CaseOptions { get; }

    public IReadOnlyList<MultiRenameSort> SortOptions { get; }

    public ICommand ApplyCommand { get; }

    public ICommand IncludeAllCommand { get; }

    public ICommand IncludeNoneCommand { get; }

    public ICommand SavePresetCommand { get; }

    public ICommand LoadPresetCommand { get; }

    public ICommand DeletePresetCommand { get; }

    public ICommand UndoCommand { get; }

    public string NamePattern
    {
        get => _namePattern;
        set => SetRuleValue(ref _namePattern, value);
    }

    public string ExtensionPattern
    {
        get => _extensionPattern;
        set => SetRuleValue(ref _extensionPattern, value);
    }

    public string SearchFor
    {
        get => _searchFor;
        set => SetRuleValue(ref _searchFor, value);
    }

    public string ReplaceWith
    {
        get => _replaceWith;
        set => SetRuleValue(ref _replaceWith, value);
    }

    public bool UseRegex
    {
        get => _useRegex;
        set => SetRuleValue(ref _useRegex, value);
    }

    public bool CaseSensitive
    {
        get => _caseSensitive;
        set => SetRuleValue(ref _caseSensitive, value);
    }

    public MultiRenameCase SelectedCase
    {
        get => _selectedCase;
        set => SetRuleValue(ref _selectedCase, value);
    }

    public int CounterStart
    {
        get => _counterStart;
        set => SetRuleValue(ref _counterStart, value);
    }

    public int CounterStep
    {
        get => _counterStep;
        set => SetRuleValue(ref _counterStep, value);
    }

    public int CounterDigits
    {
        get => _counterDigits;
        set => SetRuleValue(ref _counterDigits, Math.Max(1, value));
    }

    public MultiRenameSort SelectedSort
    {
        get => _selectedSort;
        set => SetRuleValue(ref _selectedSort, value);
    }

    public bool SortDescending
    {
        get => _sortDescending;
        set => SetRuleValue(ref _sortDescending, value);
    }

    public string SelectedPreset
    {
        get => _selectedPreset;
        set
        {
            this.RaiseAndSetIfChanged(ref _selectedPreset, value);
            if (!string.IsNullOrWhiteSpace(value))
            {
                PresetName = value;
            }
        }
    }

    public string PresetName
    {
        get => _presetName;
        set => this.RaiseAndSetIfChanged(ref _presetName, value);
    }

    public string ErrorSummary
    {
        get => _errorSummary;
        private set => this.RaiseAndSetIfChanged(ref _errorSummary, value);
    }

    public bool CanApply
    {
        get => _canApply;
        private set => this.RaiseAndSetIfChanged(ref _canApply, value);
    }

    public bool CanUndo
    {
        get => _canUndo;
        private set => this.RaiseAndSetIfChanged(ref _canUndo, value);
    }

    public override void Activate(MultiRenameNavigationParameter parameter)
    {
        _items = parameter?.Items ?? Array.Empty<MultiRenameItem>();
        ReloadPresetNames();
        CanUndo = _multiRenameService.CanUndo;
        RefreshPreview();
    }

    private void SetRuleValue<T>(ref T field, T value, [CallerMemberName] string propertyName = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value))
        {
            return;
        }

        this.RaiseAndSetIfChanged(ref field, value, propertyName);
        RefreshPreview();
    }

    private MultiRenameRule CreateRule() => new()
    {
        NamePattern = NamePattern,
        ExtensionPattern = ExtensionPattern,
        SearchFor = SearchFor,
        ReplaceWith = ReplaceWith,
        UseRegex = UseRegex,
        CaseSensitive = CaseSensitive,
        Case = SelectedCase,
        CounterStart = CounterStart,
        CounterStep = CounterStep,
        CounterDigits = CounterDigits,
        SortBy = SelectedSort,
        SortDescending = SortDescending
    };

    private void ReloadPresetNames()
    {
        var selected = SelectedPreset;
        PresetNames.Clear();
        foreach (var preset in _presetService.GetPresets())
        {
            PresetNames.Add(preset.Name);
        }

        SelectedPreset = PresetNames.FirstOrDefault(name =>
            string.Equals(name, selected, StringComparison.OrdinalIgnoreCase));
    }

    private void SavePreset()
    {
        try
        {
            _presetService.SavePreset(PresetName, CreateRule());
            var savedName = PresetName.Trim();
            ReloadPresetNames();
            SelectedPreset = PresetNames.FirstOrDefault(name =>
                string.Equals(name, savedName, StringComparison.OrdinalIgnoreCase));
            ErrorSummary = $"Preset '{savedName}' was saved.";
        }
        catch (Exception exception)
        {
            ErrorSummary = exception.Message;
        }
    }

    private void LoadPreset()
    {
        try
        {
            if (!_presetService.TryGetPreset(SelectedPreset, out var rule))
            {
                ErrorSummary = "Select a saved preset to load.";
                return;
            }

            NamePattern = rule.NamePattern;
            ExtensionPattern = rule.ExtensionPattern;
            SearchFor = rule.SearchFor;
            ReplaceWith = rule.ReplaceWith;
            UseRegex = rule.UseRegex;
            CaseSensitive = rule.CaseSensitive;
            SelectedCase = rule.Case;
            CounterStart = rule.CounterStart;
            CounterStep = rule.CounterStep;
            CounterDigits = rule.CounterDigits;
            SelectedSort = rule.SortBy;
            SortDescending = rule.SortDescending;
            ErrorSummary = $"Preset '{SelectedPreset}' was loaded.";
        }
        catch (Exception exception)
        {
            ErrorSummary = exception.Message;
        }
    }

    private void DeletePreset()
    {
        try
        {
            var deletedName = SelectedPreset;
            if (string.IsNullOrWhiteSpace(deletedName) || !_presetService.DeletePreset(deletedName))
            {
                ErrorSummary = "Select a saved preset to delete.";
                return;
            }

            ReloadPresetNames();
            ErrorSummary = $"Preset '{deletedName}' was deleted.";
        }
        catch (Exception exception)
        {
            ErrorSummary = exception.Message;
        }
    }

    private void RefreshPreview()
    {
        try
        {
            var preview = _multiRenameService.BuildPreview(_items, CreateRule());
            foreach (var existing in PreviewItems)
            {
                existing.PropertyChanged -= OnPreviewItemPropertyChanged;
            }

            PreviewItems.Clear();
            foreach (var item in preview)
            {
                item.PropertyChanged += OnPreviewItemPropertyChanged;
                PreviewItems.Add(item);
            }

            UpdateValidationState();
        }
        catch (Exception exception)
        {
            PreviewItems.Clear();
            ErrorSummary = exception.Message;
            CanApply = false;
        }
    }

    private void OnPreviewItemPropertyChanged(object sender, PropertyChangedEventArgs eventArgs)
    {
        if (eventArgs.PropertyName == nameof(MultiRenamePreview.Included))
        {
            UpdateValidationState();
        }
    }

    private void SetAllIncluded(bool included)
    {
        foreach (var item in PreviewItems)
        {
            item.Included = included;
        }

        UpdateValidationState();
    }

    private void UpdateValidationState()
    {
        _multiRenameService.Revalidate(PreviewItems.ToArray());
        var included = PreviewItems.Where(item => item.Included).ToArray();
        var errors = included.Where(item => !string.IsNullOrWhiteSpace(item.Error)).ToArray();
        ErrorSummary = errors.Length == 0
            ? string.Empty
            : $"{errors.Length} included item(s) cannot be renamed. Review the highlighted error column.";
        CanApply = included.Any(item => item.Changed) && errors.Length == 0;
    }

    private void Apply()
    {
        try
        {
            var result = _multiRenameService.Apply(PreviewItems.ToArray());
            if (!result.Succeeded)
            {
                ErrorSummary = string.Join(Environment.NewLine, result.Errors);
                CanApply = false;
                return;
            }

            Close(new MultiRenameDialogResult(result.Renamed, result.Errors));
        }
        catch (Exception exception)
        {
            ErrorSummary = exception.Message;
            CanApply = false;
        }
    }

    private void Undo()
    {
        try
        {
            var result = _multiRenameService.UndoLast();
            if (!result.Succeeded)
            {
                ErrorSummary = string.Join(Environment.NewLine, result.Errors);
                CanUndo = _multiRenameService.CanUndo;
                return;
            }

            CanUndo = false;
            Close(new MultiRenameDialogResult(result.Renamed, result.Errors));
        }
        catch (Exception exception)
        {
            ErrorSummary = exception.Message;
            CanUndo = _multiRenameService.CanUndo;
        }
    }
}
