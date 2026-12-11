using RikerCommander.Services.Abstractions.Models.State;

namespace RikerCommander.Services.Abstractions.Archive;

public interface ICreateArchiveStateService
{
    CreateArchiveStateModel GetState();

    void SaveState(CreateArchiveStateModel model);
}