using System;
using System.Threading.Tasks;
using RikerCommander.Services.Abstractions.RecursiveSearch;

namespace RikerCommander.Services.RecursiveSearch;

public class RecursiveSearchResultFactory : IRecursiveSearchResultFactory
{
    public IRecursiveSearchResult Create(Func<INodeFoundEventPublisher, Task> taskFactory) =>
        new RecursiveSearchResult(taskFactory);
}