using System.Windows.Input;
using RikerCommander.Services.Abstractions;
using RikerCommander.ViewModels.Implementations.Dialogs.NavigationParameters;
using RikerCommander.ViewModels.Implementations.Dialogs.Results;
using ReactiveUI.Binding.Reactive;
using ReactiveUI.Reactive;
using ReactiveUI.SourceGenerators;

namespace RikerCommander.ViewModels.Implementations.Dialogs;

public partial class CreateDirectoryDialogViewModel : ParameterizedDialogViewModelBase<CreateDirectoryDialogResult, CreateNodeNavigationParameter>
{
    private readonly INodeService _nodeService;
    private readonly IPathService _pathService;

    private string _directoryPath;

    [Reactive] private string _directoryName;

    public ICommand CreateCommand { get; }

    public CreateDirectoryDialogViewModel(
        INodeService nodeService,
        IPathService pathService)
    {
        _nodeService = nodeService;
        _pathService = pathService;

        var canCreate = this.WhenAnyValue(x => x.DirectoryName,
            CheckIfNameIsValid);

        CreateCommand = ReactiveCommand.Create(CreateDirectory, canCreate);
    }

    public override void Activate(CreateNodeNavigationParameter navigationParameter) =>
        _directoryPath = navigationParameter.DirectoryPath;

    private void CreateDirectory() => Close(new CreateDirectoryDialogResult(DirectoryName));

    private bool CheckIfNameIsValid(string name)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            return false;
        }

        var newFullPath = _pathService.Combine(_directoryPath, name);

        return !_nodeService.CheckIfExists(newFullPath);
    }
}