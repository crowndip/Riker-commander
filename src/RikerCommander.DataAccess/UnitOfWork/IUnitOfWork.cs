using System;
using RikerCommander.DataAccess.Repositories;

namespace RikerCommander.DataAccess.UnitOfWork;

public interface IUnitOfWork : IDisposable
{
    IRepository<T> GetRepository<T>() where T : class;

    void SaveChanges();
}