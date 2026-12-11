using System.Collections.Immutable;
using RikerCommander.Services.Abstractions.Models;

namespace RikerCommander.Services.Mac.Interfaces;

public interface IApplicationsListLoader
{
    IImmutableSet<ApplicationModel> GetInstalledApplications();
}