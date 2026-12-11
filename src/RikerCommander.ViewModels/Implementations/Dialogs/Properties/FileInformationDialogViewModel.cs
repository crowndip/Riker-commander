using RikerCommander.Services.Abstractions;
using RikerCommander.Services.Abstractions.Models;
using RikerCommander.ViewModels.Implementations.Dialogs.NavigationParameters;
using RikerCommander.ViewModels.Interfaces.Properties;

namespace RikerCommander.ViewModels.Implementations.Dialogs.Properties;

public class FileInformationDialogViewModel : ParameterizedDialogViewModelBase<FileSystemNodeNavigationParameter>
{
    private readonly IFileService _fileService;

    public IMainNodeInfoTabViewModel MainNodeInfoTabViewModel { get; }

    public FileInformationDialogViewModel(
        IFileService fileService,
        IMainNodeInfoTabViewModel mainNodeInfoTabViewModel)
    {
        _fileService = fileService;

        MainNodeInfoTabViewModel = mainNodeInfoTabViewModel;
    }

    public override void Activate(FileSystemNodeNavigationParameter parameter)
    {
        var fileModel = _fileService.GetFile(parameter.NodePath);

        SetupMainTab(fileModel);
    }

    private void SetupMainTab(FileModel fileModel)
    {
        MainNodeInfoTabViewModel.Activate(fileModel);
        MainNodeInfoTabViewModel.SetSize(fileModel.SizeBytes);
    }
}