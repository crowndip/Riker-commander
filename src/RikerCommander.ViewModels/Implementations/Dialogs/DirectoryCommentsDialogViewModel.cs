using System.Collections.ObjectModel;
using System.Linq;
using System.Windows.Input;
using RikerCommander.ViewModels.Implementations.Dialogs.Models;
using RikerCommander.ViewModels.Implementations.Dialogs.NavigationParameters;
using RikerCommander.ViewModels.Implementations.Dialogs.Results;
using ReactiveUI.Reactive;

namespace RikerCommander.ViewModels.Implementations.Dialogs;

public sealed class DirectoryCommentsDialogViewModel :
    ParameterizedDialogViewModelBase<DirectoryCommentsDialogResult, DirectoryCommentsNavigationParameter>
{
    private DirectoryCommentEntry _selectedEntry;
    private string _commentText;

    public ObservableCollection<DirectoryCommentEntry> Entries { get; } = new();

    public DirectoryCommentEntry SelectedEntry
    {
        get => _selectedEntry;
        set
        {
            if (_selectedEntry is not null)
            {
                _selectedEntry.Comment = CommentText ?? string.Empty;
            }

            this.RaiseAndSetIfChanged(ref _selectedEntry, value);
            CommentText = value?.Comment ?? string.Empty;
        }
    }

    public string CommentText
    {
        get => _commentText;
        set
        {
            this.RaiseAndSetIfChanged(ref _commentText, value);
            if (_selectedEntry is not null)
            {
                _selectedEntry.Comment = value ?? string.Empty;
            }
        }
    }

    public ICommand SaveCommand { get; }

    public DirectoryCommentsDialogViewModel()
    {
        SaveCommand = ReactiveCommand.Create(Save);
    }

    public override void Activate(DirectoryCommentsNavigationParameter parameter)
    {
        Entries.Clear();
        foreach (var entry in parameter.Entries)
        {
            Entries.Add(entry);
        }

        SelectedEntry = Entries.FirstOrDefault();
    }

    private void Save()
    {
        if (_selectedEntry is not null)
        {
            _selectedEntry.Comment = CommentText ?? string.Empty;
        }

        Close(new DirectoryCommentsDialogResult(Entries.ToArray()));
    }
}
