using RikerCommander.DataAccess.Configuration;
using RikerCommander.DataAccess.LiteDb;
using RikerCommander.DataAccess.UnitOfWork;
using Splat;

namespace RikerCommander.DependencyInjection;

public static class DataAccessBootstrapper
{
    public static void RegisterDataAccess(IMutableDependencyResolver services, IReadonlyDependencyResolver resolver)
    {
        services.RegisterLazySingleton<IUnitOfWorkFactory>(() => new LiteDbUnitOfWorkFactory(
            resolver.GetRequiredService<DatabaseConfiguration>()
        ));
    }
}