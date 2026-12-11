using System;
using RikerCommander.DataAccess.UnitOfWork;
using RikerCommander.Services.Abstractions;
using RikerCommander.Services.Abstractions.Models;
using RikerCommander.Services.Abstractions.Models.Enums;
using RikerCommander.Services.Environment.Enums;
using RikerCommander.Services.Environment.Interfaces;

namespace RikerCommander.Services;

public class IconsSettingsService : IIconsSettingsService
{
    private const string SettingsId = "IconsSettings";

    private readonly IUnitOfWorkFactory _unitOfWorkFactory;
    
    private readonly Platform _platform;
    private readonly IconsSettingsModel _default;
    private readonly IconsSettingsModel _builtin;
    
    public IconsSettingsService(
        IUnitOfWorkFactory unitOfWorkFactory,
        IPlatformService platformService)
    {
        _unitOfWorkFactory = unitOfWorkFactory;
        
        _platform = platformService.GetPlatform();
        _default = new IconsSettingsModel(IconsType.Shell);
        _builtin = new IconsSettingsModel(IconsType.Builtin);
    }

    
    public IconsSettingsModel GetIconsSettings()
    {
        if (_platform != Platform.Windows)
            return _builtin;

        using var uow = _unitOfWorkFactory.Create();
        var repository = uow.GetRepository<IconsSettingsModel>();
        
        return repository.GetById(SettingsId) ?? _default;
    }

    public void SaveIconsSettings(IconsSettingsModel iconsSettingsModel)
    {
        if (_platform != Platform.Windows)
            return;

        if (iconsSettingsModel is null)
        {
            throw new ArgumentNullException(nameof(iconsSettingsModel));
        }

        using var uow = _unitOfWorkFactory.Create();
        var repository = uow.GetRepository<IconsSettingsModel>();
        
        repository.Upsert(SettingsId, iconsSettingsModel);
    }
}