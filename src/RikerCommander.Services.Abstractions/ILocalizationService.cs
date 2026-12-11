using RikerCommander.Services.Abstractions.Models.State;

namespace RikerCommander.Services.Abstractions;

public interface ILocalizationService
{
    LanguageStateModel GetSavedLanguage();

    void SaveLanguage(LanguageStateModel language);
}