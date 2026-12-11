using System;
using System.Threading.Tasks;

namespace RikerCommander.Avalonia.Interfaces;

public interface IApplicationDispatcher
{
    void Dispatch(Action action);

    Task DispatchAsync(Func<Task> task);
}