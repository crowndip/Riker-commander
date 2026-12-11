using RikerCommander.Services.Abstractions;
using RikerCommander.Services.Abstractions.Models;

namespace RikerCommander.ViewModels.Implementations.MainWindow.FilePanels.Specifications;

public sealed class NodeNameMaskSpecification : SpecificationBase
{
    private readonly FileNameFilter _filter;

    public NodeNameMaskSpecification(string masks, bool caseSensitive, bool recursive) : base(recursive)
    {
        _filter = new FileNameFilter(masks, caseSensitive);
    }

    public override bool IsSatisfiedBy(NodeModelBase nodeModel) => _filter.IsMatch(nodeModel.Name);
}
