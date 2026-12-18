using System;
using RikerCommander.DataAccess.UnitOfWork;
using RikerCommander.Services.Abstractions;
using RikerCommander.Services.Abstractions.Models;

namespace RikerCommander.Services;

public class AppearanceSettingsService : IAppearanceSettingsService
{
    private const string SettingsId = "AppearanceSettings";

    private readonly AppearanceSettingsModel _default;
    private readonly IUnitOfWorkFactory _unitOfWorkFactory;

    private AppearanceSettingsModel _cachedSettingsValue;

    public event EventHandler AppearanceSettingsChanged;

    public AppearanceSettingsService(IUnitOfWorkFactory unitOfWorkFactory)
    {
        _unitOfWorkFactory = unitOfWorkFactory;
        _default = new AppearanceSettingsModel(false, MenuImplementationFilter.FullyImplemented);
        GetAppearanceSettings();
    }

    public AppearanceSettingsModel GetAppearanceSettings()
    {
        if (_cachedSettingsValue == null)
        {
            using var uow = _unitOfWorkFactory.Create();
            var repository = uow.GetRepository<AppearanceSettingsModel>();
            var dbModel = repository.GetById(SettingsId);
            _cachedSettingsValue = dbModel ?? _default;
        }

        return _cachedSettingsValue;
    }


    public void SaveAppearanceSettings(AppearanceSettingsModel appearanceSettingsModel)
    {
        if (appearanceSettingsModel == null)
        {
            throw new ArgumentNullException(nameof(appearanceSettingsModel));
        }

        using var uow = _unitOfWorkFactory.Create();
        var repository = uow.GetRepository<AppearanceSettingsModel>();

        repository.Upsert(SettingsId, appearanceSettingsModel);
        _cachedSettingsValue = appearanceSettingsModel;
        AppearanceSettingsChanged?.Invoke(this, EventArgs.Empty);
    }
}
