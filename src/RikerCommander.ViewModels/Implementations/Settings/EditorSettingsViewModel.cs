using RikerCommander.Services.Abstractions;
using RikerCommander.ViewModels.Interfaces.Settings;
using ReactiveUI.SourceGenerators;

namespace RikerCommander.ViewModels.Implementations.Settings;

public partial class EditorSettingsViewModel : ViewModelBase, ISettingsViewModel
{
    private readonly ITextEditorService _textEditorService;
    private string _initialExecutable;
    private bool _isActivated;

    [Reactive] private string _editorExecutable;

    public bool IsChanged => _isActivated && _initialExecutable != EditorExecutable;

    public EditorSettingsViewModel(ITextEditorService textEditorService)
    {
        _textEditorService = textEditorService;
    }

    public void Activate()
    {
        if (_isActivated)
        {
            return;
        }
        EditorExecutable = _initialExecutable = _textEditorService.GetExecutable();
        _isActivated = true;
    }

    public void SaveChanges()
    {
        _textEditorService.SetExecutable(EditorExecutable);
        _initialExecutable = EditorExecutable;
    }
}
