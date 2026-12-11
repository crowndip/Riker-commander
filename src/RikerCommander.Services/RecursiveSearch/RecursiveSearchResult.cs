using System;
using System.Threading.Tasks;
using RikerCommander.Extensions;
using RikerCommander.Services.Abstractions.Models.EventArgs;
using RikerCommander.Services.Abstractions.RecursiveSearch;

namespace RikerCommander.Services.RecursiveSearch;

public class RecursiveSearchResult : IRecursiveSearchResult, INodeFoundEventPublisher
{
    private readonly Func<INodeFoundEventPublisher, Task> _taskFactory;

    public Lazy<Task> Task => new(() => _taskFactory(this));

    public event EventHandler<NodeFoundEventArgs> NodeFoundEvent;

    public RecursiveSearchResult(Func<INodeFoundEventPublisher, Task> taskFactory)
    {
        _taskFactory = taskFactory;
    }

    public void RaiseNodeFoundEvent(string nodePath) =>
        NodeFoundEvent.Raise(this, new NodeFoundEventArgs(nodePath));
}