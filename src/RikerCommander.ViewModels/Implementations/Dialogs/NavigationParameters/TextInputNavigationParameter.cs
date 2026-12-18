using RikerCommander.ViewModels.Services;

namespace RikerCommander.ViewModels.Implementations.Dialogs.NavigationParameters;

/// <summary>
/// Describes a reusable single-value prompt used by menu operations.
/// </summary>
public sealed class TextInputNavigationParameter : NavigationParameterBase
{
    public string Title { get; }
    public string Prompt { get; }
    public string InitialValue { get; }
    public bool ShowSelectionOptions { get; }
    public bool IncludeDirectories { get; }
    public bool CaseSensitive { get; }
    public bool AllowEmpty { get; }

    public TextInputNavigationParameter(string title, string prompt, string initialValue = "", bool showSelectionOptions = false,
        bool includeDirectories = false, bool caseSensitive = false, bool allowEmpty = false)
    {
        Title = title;
        Prompt = prompt;
        InitialValue = initialValue ?? string.Empty;
        ShowSelectionOptions = showSelectionOptions;
        IncludeDirectories = includeDirectories;
        CaseSensitive = caseSensitive;
        AllowEmpty = allowEmpty;
    }
}
