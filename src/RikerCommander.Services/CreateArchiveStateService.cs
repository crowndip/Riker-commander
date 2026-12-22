using System;
using RikerCommander.DataAccess.Models;
using RikerCommander.DataAccess.UnitOfWork;
using RikerCommander.Services.Abstractions.Archive;
using RikerCommander.Services.Abstractions.Models.Enums;
using RikerCommander.Services.Abstractions.Models.State;

namespace RikerCommander.Services;

public class CreateArchiveStateService : ICreateArchiveStateService
{
    private const string Key = "CreateArchiveSettings";

    private readonly IUnitOfWorkFactory _unitOfWorkFactory;

    public CreateArchiveStateService(
        IUnitOfWorkFactory unitOfWorkFactory)
    {
        _unitOfWorkFactory = unitOfWorkFactory;
    }

    public CreateArchiveStateModel GetState()
    {
        using var unitOfWork = _unitOfWorkFactory.Create();
        var repository = unitOfWork.GetRepository<CreateArchiveSettings>();
        var dbModel = repository.GetById(Key) ?? CreateArchiveSettings.Empty;

        return CreateFrom(dbModel);
    }

    public void SaveState(CreateArchiveStateModel model)
    {
        if (model is null)
        {
            throw new ArgumentNullException(nameof(model));
        }

        using var unitOfWork = _unitOfWorkFactory.Create();
        var repository = unitOfWork.GetRepository<CreateArchiveSettings>();
        var dbModel = CreateFrom(model);
        repository.Upsert(Key, dbModel);

        unitOfWork.SaveChanges();
    }

    private static CreateArchiveStateModel CreateFrom(CreateArchiveSettings model) =>
        new()
        {
            ArchiveType = (ArchiveType) model.ArchiveType,
            CompressionLevel = Math.Clamp(model.CompressionLevel, 0, 9)
        };

    private static CreateArchiveSettings CreateFrom(CreateArchiveStateModel model) =>
        new()
        {
            ArchiveType = (int) model.ArchiveType,
            CompressionLevel = Math.Clamp(model.CompressionLevel, 0, 9)
        };
}