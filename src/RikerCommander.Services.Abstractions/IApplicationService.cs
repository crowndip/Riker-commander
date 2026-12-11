using System.Collections.Generic;
using System.Threading.Tasks;
using RikerCommander.Services.Abstractions.Models;

namespace RikerCommander.Services.Abstractions;

public interface IApplicationService
{
    Task<IEnumerable<ApplicationModel>> GetAssociatedApplicationsAsync(string fileExtension);

    Task<IEnumerable<ApplicationModel>> GetInstalledApplicationsAsync();
}