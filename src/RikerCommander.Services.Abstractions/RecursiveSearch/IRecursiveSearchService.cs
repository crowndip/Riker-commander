using System.Threading;
using RikerCommander.Services.Abstractions.Models;
using RikerCommander.Services.Abstractions.Specifications;

namespace RikerCommander.Services.Abstractions.RecursiveSearch;

public interface IRecursiveSearchService
{
    IRecursiveSearchResult Search(string directory, ISpecification<NodeModelBase> specification,
        CancellationToken cancellationToken);
}