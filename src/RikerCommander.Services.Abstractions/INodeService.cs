using RikerCommander.Services.Abstractions.Models;

namespace RikerCommander.Services.Abstractions;

public interface INodeService
{
    bool CheckIfExists(string nodePath);

    NodeModelBase GetNode(string nodePath);
}