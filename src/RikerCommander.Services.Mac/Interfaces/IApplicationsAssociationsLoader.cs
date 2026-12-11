using System.Collections.Generic;
using System.Threading.Tasks;
using RikerCommander.Services.Abstractions.Models;

namespace RikerCommander.Services.Mac.Interfaces;

public interface IApplicationsAssociationsLoader
{
    Task<IReadOnlyDictionary<string, ISet<ApplicationModel>>> LoadAssociatedApplicationsAsync(
        IEnumerable<ApplicationModel> installedApps);
}