using System.IO;
using RikerCommander.DataAccess.Configuration;
using RikerCommander.DataAccess.UnitOfWork;
using LiteDB;

namespace RikerCommander.DataAccess.LiteDb;

public class LiteDbUnitOfWorkFactory : IUnitOfWorkFactory
{
    private readonly DatabaseConfiguration _databaseConfiguration;

    public LiteDbUnitOfWorkFactory(DatabaseConfiguration databaseConfiguration)
    {
        _databaseConfiguration = databaseConfiguration;
    }

    public IUnitOfWork Create()
    {
        var database = _databaseConfiguration.UseInMemoryDatabase
            ? CreateInMemoryDatabase()
            : CreateDatabaseFromConnectionString();

        return new LiteDbUnitOfWork(database);
    }

    private static LiteDatabase CreateInMemoryDatabase() => new(new MemoryStream());

    private LiteDatabase CreateDatabaseFromConnectionString() =>
        new(_databaseConfiguration.ConnectionString);
}