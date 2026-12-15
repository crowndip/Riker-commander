using System.Threading.Tasks;
using System.Windows.Input;

namespace RikerCommander.ViewModels.Interfaces.Menu;

public interface IMenuViewModel
{
    ICommand MenuCommand { get; }

    /// <summary>Runs a command line in a visible shell, in the active panel's directory.</summary>
    Task RunCommandLineAsync(string command);
}