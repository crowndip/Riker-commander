using RikerCommander.Services.Abstractions.Models;
using RikerCommander.ViewModels.Interfaces.MainWindow.FilePanels;

namespace RikerCommander.ViewModels.Implementations.MainWindow.FilePanels.Specifications;

public abstract class SpecificationBase : INodeSpecification
{
    public bool IsRecursive { get; }

    protected SpecificationBase(bool isRecursive)
    {
        IsRecursive = isRecursive;
    }

    public abstract bool IsSatisfiedBy(NodeModelBase nodeModel);
}