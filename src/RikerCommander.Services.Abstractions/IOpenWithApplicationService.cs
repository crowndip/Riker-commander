using RikerCommander.Services.Abstractions.Models;

namespace RikerCommander.Services.Abstractions;

public interface IOpenWithApplicationService
{
    ApplicationModel GetSelectedApplication(string fileExtension);

    void SaveSelectedApplication(string fileExtension, ApplicationModel selectedApplication);
}