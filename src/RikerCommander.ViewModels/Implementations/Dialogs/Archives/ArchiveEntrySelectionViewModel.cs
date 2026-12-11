using RikerCommander.Services.Abstractions.Models.Archive;
using ReactiveUI.Reactive;

namespace RikerCommander.ViewModels.Implementations.Dialogs.Archives;

public sealed class ArchiveEntrySelectionViewModel : ViewModelBase
{
    private bool _isSelected;

    public string Key { get; }

    public bool IsDirectory { get; }

    public long Size { get; }

    public long CompressedSize { get; }

    public string Type => IsDirectory ? "Directory" : "File";

    public bool IsSelected
    {
        get => _isSelected;
        set => this.RaiseAndSetIfChanged(ref _isSelected, value);
    }

    public ArchiveEntrySelectionViewModel(ArchiveEntryInfo entry, bool isSelected = true)
    {
        Key = entry.Key;
        IsDirectory = entry.IsDirectory;
        Size = entry.Size;
        CompressedSize = entry.CompressedSize;
        _isSelected = isSelected;
    }
}