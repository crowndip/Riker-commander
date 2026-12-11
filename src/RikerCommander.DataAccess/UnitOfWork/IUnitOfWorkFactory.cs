namespace RikerCommander.DataAccess.UnitOfWork;

public interface IUnitOfWorkFactory
{
    IUnitOfWork Create();
}