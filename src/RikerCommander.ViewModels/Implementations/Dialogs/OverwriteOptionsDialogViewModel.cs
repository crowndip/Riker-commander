using System;
using System.Windows.Input;
using RikerCommander.Services.Abstractions;
using RikerCommander.Services.Abstractions.Models;
using RikerCommander.Services.Abstractions.Models.Enums;
using RikerCommander.Services.Abstractions.Models.Operations;
using RikerCommander.ViewModels.Factories.Interfaces;
using RikerCommander.ViewModels.Implementations.Dialogs.NavigationParameters;
using RikerCommander.ViewModels.Implementations.Dialogs.Results;
using RikerCommander.ViewModels.Interfaces.MainWindow.FilePanels.Nodes;
using ReactiveUI.Binding.Reactive;
using ReactiveUI.Reactive;
using ReactiveUI.SourceGenerators;

namespace RikerCommander.ViewModels.Implementations.Dialogs;

public partial class OverwriteOptionsDialogViewModel : ParameterizedDialogViewModelBase<OverwriteOptionsDialogResult, OverwriteOptionsNavigationParameter>
{
    private readonly IFileService _fileService;
    private readonly IFileSystemNodeViewModelFactory _fileSystemNodeViewModelFactory;
    private readonly IFileNameGenerationService _fileNameGenerationService;
    private readonly IPathService _pathService;

    [Reactive] private bool _shouldApplyToAll;

    [Reactive] private string _newFileName;

    [Reactive] private string _destinationDirectoryName;

    [Reactive] private IFileSystemNodeViewModel _replaceWithFileViewModel;

    [Reactive] private IFileSystemNodeViewModel _originalFileViewModel;

    [Reactive] private bool _areMultipleFilesAvailable;

    public ICommand SkipCommand { get; }

    public ICommand ReplaceCommand { get; }

    public ICommand ReplaceIfOlderCommand { get; }

    public ICommand RenameCommand { get; }

    public OverwriteOptionsDialogViewModel(
        IFileService fileService,
        IFileSystemNodeViewModelFactory fileSystemNodeViewModelFactory,
        IFileNameGenerationService fileNameGenerationService,
        IPathService pathService)
    {
        _fileService = fileService;
        _fileSystemNodeViewModelFactory = fileSystemNodeViewModelFactory;
        _fileNameGenerationService = fileNameGenerationService;
        _pathService = pathService;

        SkipCommand = ReactiveCommand.Create(Skip);
        ReplaceCommand = ReactiveCommand.Create(Replace);
        ReplaceIfOlderCommand = ReactiveCommand.Create(ReplaceIfOlder);

        var canRename = this.WhenAnyValue(x => x.NewFileName,
            (Func<string, bool>) (_ => CheckIfDestinationNotExists()));
        RenameCommand = ReactiveCommand.Create(Rename, canRename);
    }

    public override void Activate(OverwriteOptionsNavigationParameter parameter)
    {
        var sourceFileModel = _fileService.GetFile(parameter.SourceFilePath);
        ReplaceWithFileViewModel = CreateFrom(sourceFileModel);

        var destinationFileModel = _fileService.GetFile(parameter.DestinationFilePath);
        OriginalFileViewModel = CreateFrom(destinationFileModel);

        var destinationDirectory = _pathService.GetParentDirectory(destinationFileModel.FullPath);
        NewFileName = _fileNameGenerationService.GenerateName(sourceFileModel.Name, destinationDirectory);
        DestinationDirectoryName = _pathService.GetFileName(destinationDirectory);

        AreMultipleFilesAvailable = parameter.AreMultipleFilesAvailable;
    }

    private void Skip() => Close(CreateFrom(OperationContinuationMode.Skip));

    private void Replace() => Close(CreateFrom(OperationContinuationMode.Overwrite));

    private void ReplaceIfOlder() => Close(CreateFrom(OperationContinuationMode.OverwriteIfOlder));

    private void Rename()
    {
        var options = OperationContinuationOptions.CreateRenamingContinuationOptions(
            ReplaceWithFileViewModel.FullPath,
            ShouldApplyToAll,
            GetDestinationFilePath()
        );

        Close(options);
    }

    private void Close(OperationContinuationOptions options) =>
        Close(new OverwriteOptionsDialogResult(options));

    private OperationContinuationOptions CreateFrom(OperationContinuationMode mode) =>
        OperationContinuationOptions.CreateContinuationOptions(
            ReplaceWithFileViewModel.FullPath,
            ShouldApplyToAll,
            mode
        );

    private IFileSystemNodeViewModel CreateFrom(FileModel fileModel) =>
        _fileSystemNodeViewModelFactory.Create(fileModel);

    private bool CheckIfDestinationNotExists() =>
        OriginalFileViewModel is null || !_fileService.CheckIfExists(GetDestinationFilePath());

    private string GetDestinationFilePath()
    {
        var destinationDirectory = _pathService.GetParentDirectory(OriginalFileViewModel.FullPath);

        return _pathService.Combine(destinationDirectory, NewFileName);
    }
}