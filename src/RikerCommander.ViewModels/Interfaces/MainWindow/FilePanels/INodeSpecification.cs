using RikerCommander.Services.Abstractions.Models;
using RikerCommander.Services.Abstractions.Specifications;

namespace RikerCommander.ViewModels.Interfaces.MainWindow.FilePanels;

public interface INodeSpecification : ISpecification<NodeModelBase>
{
    bool IsRecursive { get; }
}