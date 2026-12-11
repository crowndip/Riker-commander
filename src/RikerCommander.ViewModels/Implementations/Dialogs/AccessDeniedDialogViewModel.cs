using RikerCommander.ViewModels.Implementations.Dialogs.NavigationParameters;
using ReactiveUI.SourceGenerators;

namespace RikerCommander.ViewModels.Implementations.Dialogs;

public partial class AccessDeniedDialogViewModel : ParameterizedDialogViewModelBase<AccessDeniedNavigationParameter>
{
    [Reactive] private string _directory;

    public override void Activate(AccessDeniedNavigationParameter parameter)
    {
        Directory = parameter.Directory;
    }
}