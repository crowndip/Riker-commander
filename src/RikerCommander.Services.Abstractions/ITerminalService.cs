using RikerCommander.Services.Abstractions.Models.State;

namespace RikerCommander.Services.Abstractions;

public interface ITerminalService
{
    void Open(string directory);

    TerminalSettingsStateModel GetTerminalSettings();

    void SetTerminalSettings(TerminalSettingsStateModel terminalSettingsState);
}