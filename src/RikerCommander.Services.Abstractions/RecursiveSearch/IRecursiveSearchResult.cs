using System;
using System.Threading.Tasks;
using RikerCommander.Services.Abstractions.Models.EventArgs;

namespace RikerCommander.Services.Abstractions.RecursiveSearch;

public interface IRecursiveSearchResult
{
    Lazy<Task> Task { get; }

    event EventHandler<NodeFoundEventArgs> NodeFoundEvent;
}