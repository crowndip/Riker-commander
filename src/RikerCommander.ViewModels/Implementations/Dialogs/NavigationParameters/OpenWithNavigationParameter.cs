using RikerCommander.Services.Abstractions.Models;
using RikerCommander.ViewModels.Services;

namespace RikerCommander.ViewModels.Implementations.Dialogs.NavigationParameters;

public class OpenWithNavigationParameter : NavigationParameterBase
{
    public string FileExtension { get; }

    public ApplicationModel Application { get; }

    public OpenWithNavigationParameter(string fileExtension, ApplicationModel application)
    {
        FileExtension = fileExtension;
        Application = application;
    }
}