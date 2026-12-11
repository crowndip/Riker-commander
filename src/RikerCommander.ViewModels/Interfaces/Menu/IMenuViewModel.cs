using System.Windows.Input;

namespace RikerCommander.ViewModels.Interfaces.Menu;

public interface IMenuViewModel
{
    ICommand MenuCommand { get; }
}