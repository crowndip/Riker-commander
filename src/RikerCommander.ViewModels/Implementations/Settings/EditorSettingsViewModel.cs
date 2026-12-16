using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Windows.Input;
using RikerCommander.Services.Abstractions;
using RikerCommander.ViewModels.Interfaces.Settings;
using ReactiveUI.Reactive;
using ReactiveUI.SourceGenerators;

namespace RikerCommander.ViewModels.Implementations.Settings;

public sealed partial class ExtensionEditorViewModel : ViewModelBase
{
    [Reactive] private string _extension = string.Empty;
    [Reactive] private string _executable = string.Empty;
}

public partial class EditorSettingsViewModel : ViewModelBase, ISettingsViewModel
{
    private readonly ITextEditorService _textEditorService;
    private string _initialExecutable;
    private (string Extension, string Executable)[] _initialEditors = Array.Empty<(string, string)>();
    private bool _isActivated;

    [Reactive] private string _editorExecutable;
    [Reactive] private ExtensionEditorViewModel _selectedEditor;

    public ObservableCollection<ExtensionEditorViewModel> ExtensionEditors { get; } = new();

    public ICommand AddEditorCommand { get; }
    public ICommand RemoveEditorCommand { get; }

    public bool IsChanged => _isActivated && (_initialExecutable != EditorExecutable ||
        !_initialEditors.SequenceEqual(ExtensionEditors.Select(row => (row.Extension, row.Executable))));

    public EditorSettingsViewModel(ITextEditorService textEditorService)
    {
        _textEditorService = textEditorService;
        AddEditorCommand = ReactiveCommand.Create(() =>
        {
            var editor = new ExtensionEditorViewModel();
            ExtensionEditors.Add(editor);
            SelectedEditor = editor;
        });
        RemoveEditorCommand = ReactiveCommand.Create(() =>
        {
            if (SelectedEditor is not null)
            {
                ExtensionEditors.Remove(SelectedEditor);
                SelectedEditor = ExtensionEditors.LastOrDefault();
            }
        });
    }

    public void Activate()
    {
        if (_isActivated)
        {
            return;
        }
        EditorExecutable = _textEditorService.GetExecutable();
        foreach (var (extension, executable) in _textEditorService.GetExtensionEditors())
        {
            ExtensionEditors.Add(new ExtensionEditorViewModel { Extension = extension, Executable = executable });
        }
        CaptureSavedSettings();
        _isActivated = true;
    }

    public void SaveChanges()
    {
        var editors = new Dictionary<string, string>();
        foreach (var row in ExtensionEditors)
        {
            if (!editors.TryAdd(row.Extension, row.Executable))
            {
                throw new ArgumentException($"An editor is already configured for '{row.Extension}'.");
            }
        }
        _textEditorService.SaveSettings(EditorExecutable, editors);
        CaptureSavedSettings();
    }

    private void CaptureSavedSettings()
    {
        _initialExecutable = EditorExecutable;
        _initialEditors = ExtensionEditors.Select(row => (row.Extension, row.Executable)).ToArray();
    }
}
