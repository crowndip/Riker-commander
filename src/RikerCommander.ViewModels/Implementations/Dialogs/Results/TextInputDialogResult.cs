using RikerCommander.ViewModels.Services;

namespace RikerCommander.ViewModels.Implementations.Dialogs.Results;

public sealed class TextInputDialogResult : DialogResultBase
{
    public string Text { get; }
    public bool IncludeDirectories { get; }
    public bool CaseSensitive { get; }

    public TextInputDialogResult(string text, bool includeDirectories = false, bool caseSensitive = false)
    {
        Text = text;
        IncludeDirectories = includeDirectories;
        CaseSensitive = caseSensitive;
    }
}
