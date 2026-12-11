using RikerCommander.DataAccess.UnitOfWork;
using RikerCommander.Services.Abstractions.Models.State;
using RikerCommander.Services.AllPlatforms;
using RikerCommander.Services.Environment.Interfaces;

namespace RikerCommander.Services.Windows;

public class WindowsTerminalService : TerminalServiceBase
{
    public WindowsTerminalService(
        IProcessService processService,
        IUnitOfWorkFactory unitOfWorkFactory)
        : base(processService, unitOfWorkFactory)
    {

    }

    protected override TerminalSettingsStateModel GetDefaultSettings() =>
        new()
        {
            Command = "cmd",
            Arguments = "/K \"cd /d {0}\""
        };
}