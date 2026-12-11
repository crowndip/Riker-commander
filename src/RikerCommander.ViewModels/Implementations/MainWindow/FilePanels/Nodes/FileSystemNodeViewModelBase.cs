using System;
using System.IO;
using System.Threading.Tasks;
using System.Windows.Input;
using RikerCommander.Services.Abstractions.Behaviors;
using RikerCommander.ViewModels.Implementations.MainWindow.FilePanels.Enums;
using RikerCommander.ViewModels.Interfaces.Behaviors;
using RikerCommander.ViewModels.Interfaces.MainWindow.FilePanels.Nodes;
using RikerCommander.ViewModels.Services.Interfaces;
using ReactiveUI.Reactive;
using ReactiveUI.SourceGenerators;

namespace RikerCommander.ViewModels.Implementations.MainWindow.FilePanels.Nodes;

public abstract partial class FileSystemNodeViewModelBase : ViewModelBase, IFileSystemNodeViewModel
{
    private readonly IFileSystemNodeOpeningBehavior _fileSystemNodeOpeningBehavior;
    private readonly IFileSystemNodePropertiesBehavior _fileSystemNodePropertiesBehavior;
    private readonly IFileSystemNodeFacade _fileSystemNodeFacade;

    public DateTime LastModifiedDateTime { get; set; }

    public string FullPath { get; set; }

    public string Name { get; set; }

    public string FullName { get; set; }

    public string Comment { get; set; } = string.Empty;

    [Reactive(SetModifier = AccessModifier.Private)] private string _customColumn1 = string.Empty;

    [Reactive(SetModifier = AccessModifier.Private)] private string _customColumn2 = string.Empty;

    [Reactive(SetModifier = AccessModifier.Private)] private string _customColumn3 = string.Empty;

    [Reactive(SetModifier = AccessModifier.Private)] private string _customColumn4 = string.Empty;

    [Reactive] private bool _isEditing;

    [Reactive] private bool _isCursor;

    public bool IsArchive => _fileSystemNodeFacade.CheckIfNodeIsArchive(FullPath);

    public bool ShouldShowOpenSubmenu { get; }

    public ICommand OpenCommand { get; }

    public ICommand OpenWithCommand { get; }

    public ICommand PackCommand { get; }

    public ICommand ExtractCommand { get; }

    public ICommand RenameCommand { get; }

    public ICommand RenameInDialogCommand { get; }

    public ICommand CopyToClipboardCommand { get; }

    public ICommand DeleteCommand { get; }

    public ICommand CopyCommand { get; }

    public ICommand MoveCommand { get; }

    public ICommand ShowPropertiesCommand { get; }

    protected FileSystemNodeViewModelBase(
        IFileSystemNodeOpeningBehavior fileSystemNodeOpeningBehavior,
        IFileSystemNodePropertiesBehavior fileSystemNodePropertiesBehavior,
        IFileSystemNodeFacade fileSystemNodeFacade,
        bool shouldShowOpenSubmenu)
    {
        _fileSystemNodeOpeningBehavior = fileSystemNodeOpeningBehavior;
        _fileSystemNodePropertiesBehavior = fileSystemNodePropertiesBehavior;
        _fileSystemNodeFacade = fileSystemNodeFacade;

        ShouldShowOpenSubmenu = shouldShowOpenSubmenu;

        OpenCommand = ReactiveCommand.CreateFromTask(OpenAsync);
        OpenWithCommand = ReactiveCommand.Create(OpenWithAsync);
        PackCommand = ReactiveCommand.CreateFromTask(PackAsync);
        ExtractCommand = ReactiveCommand.CreateFromTask<ExtractCommandType>(ExtractAsync);
        RenameCommand = ReactiveCommand.Create(Rename);
        RenameInDialogCommand = ReactiveCommand.CreateFromTask(RenameInDialogAsync);
        CopyToClipboardCommand = ReactiveCommand.CreateFromTask(CopyToClipboardAsync);
        DeleteCommand = ReactiveCommand.CreateFromTask(DeleteAsync);
        CopyCommand = ReactiveCommand.CreateFromTask(CopyAsync);
        MoveCommand = ReactiveCommand.CreateFromTask(MoveAsync);
        ShowPropertiesCommand = ReactiveCommand.CreateFromTask(ShowPropertiesAsync);
    }

    private Task OpenAsync()
    {
        var extension = Path.GetExtension(FullPath);
        if (this is IFileViewModel &&
            (extension.Equals(".zip", StringComparison.OrdinalIgnoreCase) ||
             extension.Equals(".7z", StringComparison.OrdinalIgnoreCase)))
        {
            return _fileSystemNodeFacade.OpenArchiveAsync(FullPath);
        }

        _fileSystemNodeOpeningBehavior.Open(FullPath);
        return Task.CompletedTask;
    }

    private Task PackAsync() => _fileSystemNodeFacade.PackAsync(FullPath);

    private Task OpenWithAsync() => _fileSystemNodeFacade.OpenWithAsync(_fileSystemNodeOpeningBehavior, FullPath);

    private Task ExtractAsync(ExtractCommandType commandType) => _fileSystemNodeFacade.ExtractAsync(commandType, FullPath);

    private void Rename() => IsEditing = !_fileSystemNodeFacade.Rename(FullName, FullPath);

    private Task RenameInDialogAsync() => _fileSystemNodeFacade.RenameInDialogAsync(FullPath);

    private Task CopyToClipboardAsync() => _fileSystemNodeFacade.CopyToClipboardAsync(FullPath);

    private Task DeleteAsync() => _fileSystemNodeFacade.DeleteAsync(FullPath);

    private Task CopyAsync() => _fileSystemNodeFacade.CopyAsync(FullPath);

    private Task MoveAsync() => _fileSystemNodeFacade.MoveAsync(FullPath);

    private Task ShowPropertiesAsync() => _fileSystemNodePropertiesBehavior.ShowPropertiesAsync(FullPath);

    public void SetCustomColumnValue(int index, string value)
    {
        value ??= string.Empty;
        switch (index)
        {
            case 0:
                CustomColumn1 = value;
                break;
            case 1:
                CustomColumn2 = value;
                break;
            case 2:
                CustomColumn3 = value;
                break;
            case 3:
                CustomColumn4 = value;
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(index));
        }
    }

    public void ClearCustomColumnValues()
    {
        CustomColumn1 = string.Empty;
        CustomColumn2 = string.Empty;
        CustomColumn3 = string.Empty;
        CustomColumn4 = string.Empty;
    }
}