using RikerCommander.Services.Abstractions.Models;

namespace RikerCommander.ViewModels.Implementations.MainWindow.FilePanels.Specifications;

public class EmptySpecification : SpecificationBase
{
    public EmptySpecification(bool isRecursive)
        : base(isRecursive)
    {

    }

    public override bool IsSatisfiedBy(NodeModelBase nodeModel) => true;
}