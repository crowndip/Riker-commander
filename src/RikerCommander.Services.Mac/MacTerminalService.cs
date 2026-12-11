using RikerCommander.DataAccess.UnitOfWork;
using RikerCommander.Services.Abstractions.Models.State;
using RikerCommander.Services.AllPlatforms;
using RikerCommander.Services.Environment.Interfaces;

namespace RikerCommander.Services.Mac;

public class MacTerminalService : TerminalServiceBase
{
    public MacTerminalService(
        IProcessService processService,
        IUnitOfWorkFactory unitOfWorkFactory)
        : base(processService, unitOfWorkFactory)
    {

    }

    protected override TerminalSettingsStateModel GetDefaultSettings() =>
        new()
        {
            Command = "open",
            Arguments = "-a Terminal \"{0}\""
        };

    protected override string Escape(string directory) =>
        directory.Replace("\"", @"\""");
}