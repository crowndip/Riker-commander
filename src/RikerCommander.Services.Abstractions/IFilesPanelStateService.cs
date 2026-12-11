using RikerCommander.Services.Abstractions.Models.State;

namespace RikerCommander.Services.Abstractions;

public interface IFilesPanelStateService
{
    PanelStateModel GetPanelState();

    void SavePanelState(PanelStateModel model);
}