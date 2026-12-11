using System;
using System.Linq;
using System.Reactive.Linq;
using System.Windows.Input;
using RikerCommander.Avalonia.Interfaces;
using RikerCommander.Extensions;
using RikerCommander.Services.Environment.Interfaces;
using RikerCommander.ViewModels.Configuration;
using RikerCommander.ViewModels.Implementations.MainWindow.FilePanels.Specifications;
using RikerCommander.ViewModels.Interfaces.MainWindow.FilePanels;
using RikerCommander.ViewModels.Services.Interfaces;
using ReactiveUI.Binding.Reactive;
using ReactiveUI.Reactive;
using ReactiveUI.SourceGenerators;
using ReactiveUI.Validation.Reactive.Extensions;

namespace RikerCommander.ViewModels.Implementations.MainWindow.FilePanels;

public partial class SearchViewModel : ValidatableViewModelBase, ISearchViewModel
{
    private readonly IRegexService _regexService;
    private readonly IApplicationDispatcher _applicationDispatcher;

    private bool HasText => !string.IsNullOrEmpty(SearchText);

    private bool IsValid => !IsSearchEnabled || (IsRegexSearchEnabled
        ? _regexService.ValidateRegex(SearchText)
        : SearchText?.Count(character => character == '|') is not > 1);

    [Reactive] private string _searchText;

    [Reactive] private bool _isSearchCaseSensitive;

    [Reactive] private bool _isRegexSearchEnabled;

    [Reactive] private bool _isSearchEnabled;

    [Reactive] private bool _isRecursiveSearchEnabled;

    public event EventHandler<EventArgs> SearchSettingsChanged;

    public ICommand ToggleSearchCommand { get; }

    public SearchViewModel(
        IRegexService regexService,
        IResourceProvider resourceProvider,
        IApplicationDispatcher applicationDispatcher,
        SearchViewModelConfiguration searchViewModelConfiguration)
    {
        _regexService = regexService;
        _applicationDispatcher = applicationDispatcher;

        ToggleSearchCommand = ReactiveCommand.Create(ToggleSearch);

        Reset();

        this.ValidationRule(
            vm => vm.SearchText,
            this.WhenAnyValue(x => x.IsRegexSearchEnabled, x => x.SearchText)
                .Select(_ => !HasText || !IsRegexSearchEnabled || IsValid),
            resourceProvider.GetResourceByName(searchViewModelConfiguration.InvalidRegexResourceName)
        );
        this.ValidationRule(vm => vm.SearchText,
            this.WhenAnyValue(x => x.SearchText, x => x.IsRegexSearchEnabled)
                .Select(_ => IsRegexSearchEnabled || SearchText?.Count(character => character == '|') is not > 1),
            "Use one | between include and exclude masks.");
        this.WhenAnyValue(
                x => x.SearchText,
                x => x.IsSearchEnabled,
                x => x.IsRegexSearchEnabled,
                x => x.IsSearchCaseSensitive,
                x => x.IsRecursiveSearchEnabled)
            .Throttle(TimeSpan.FromMilliseconds(searchViewModelConfiguration.TimeoutMs))
            .Subscribe(_ => FireSettingsChangedEvent());
    }

    public INodeSpecification GetSpecification() =>
        (IsSearchEnabled, IsRegexSearchEnabled) switch
        {
            (true, true) when HasText && IsValid => new NodeNameRegexSpecification(_regexService, SearchText, IsSearchCaseSensitive, IsRecursiveSearchEnabled),
            (true, false) when HasText && IsValid && SearchText.IndexOfAny(new[] {'*', '?', ';', '|'}) >= 0 =>
                new NodeNameMaskSpecification(SearchText, IsSearchCaseSensitive, IsRecursiveSearchEnabled),
            (true, false) when HasText && IsValid => new NodeNameTextSpecification(SearchText, IsSearchCaseSensitive, IsRecursiveSearchEnabled),
            _ => new EmptySpecification(IsSearchEnabled && IsRecursiveSearchEnabled)
        };

    public void ToggleSearch()
    {
        Reset();
        IsSearchEnabled = !IsSearchEnabled;
    }

    private void Reset() => SearchText = string.Empty;

    private void FireSettingsChangedEvent()
    {
        if (IsValid)
        {
            _applicationDispatcher.Dispatch(() => SearchSettingsChanged.Raise(this, EventArgs.Empty));
        }
    }
}