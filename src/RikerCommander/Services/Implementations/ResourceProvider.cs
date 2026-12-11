using System;
using RikerCommander.Properties;
using RikerCommander.ViewModels.Services.Interfaces;

namespace RikerCommander.Services.Implementations;

public class ResourceProvider : IResourceProvider
{
    public string GetResourceByName(string name) =>
        Resources.ResourceManager.GetString(name) ?? throw new ArgumentException(name);
}