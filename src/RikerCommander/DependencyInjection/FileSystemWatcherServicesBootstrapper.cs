using RikerCommander.Services.Abstractions;
using RikerCommander.Services.FileSystemWatcher.Configuration;
using RikerCommander.Services.FileSystemWatcher.Implementations;
using RikerCommander.Services.FileSystemWatcher.Interfaces;
using Splat;

namespace RikerCommander.DependencyInjection;

public static class FileSystemWatcherServicesBootstrapper
{
    public static void RegisterFileSystemWatcherServices(IMutableDependencyResolver services, IReadonlyDependencyResolver resolver)
    {
        services.RegisterLazySingleton<IFileSystemWatcherFactory>(() => new FileSystemWatcherFactory(
            resolver.GetRequiredService<IPathService>(),
            resolver.GetRequiredService<FileSystemWatcherConfiguration>()
        ));
    }
}