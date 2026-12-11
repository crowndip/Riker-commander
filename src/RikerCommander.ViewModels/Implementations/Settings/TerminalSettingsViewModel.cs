using RikerCommander.Services.Abstractions;
using RikerCommander.Services.Abstractions.Models.State;
using RikerCommander.ViewModels.Interfaces.Settings;
using ReactiveUI.SourceGenerators;

namespace RikerCommander.ViewModels.Implementations.Settings;

public partial class TerminalSettingsViewModel : ViewModelBase, ISettingsViewModel
{
    private readonly ITerminalService _terminalService;

    private string _initialCommandText;
    private string _initialCommandArguments;
    private bool _isActivated;

    [Reactive] private string _terminalCommandText;

    [Reactive] private string _terminalCommandArguments;

    public bool IsChanged => _initialCommandText != TerminalCommandText
                             || _initialCommandArguments != TerminalCommandArguments;

    public TerminalSettingsViewModel(
        ITerminalService terminalService)
    {
        _terminalService = terminalService;
    }

    public void Activate()
    {
        if (_isActivated)
        {
            return;
        }

        _isActivated = true;

        var (command, arguments) = _terminalService.GetTerminalSettings();

        TerminalCommandText = _initialCommandText = command;
        TerminalCommandArguments = _initialCommandArguments = arguments;
    }

    public void SaveChanges()
    {
        var settings = new TerminalSettingsStateModel
        {
            Command = TerminalCommandText,
            Arguments = TerminalCommandArguments
        };

        _terminalService.SetTerminalSettings(settings);
    }
}