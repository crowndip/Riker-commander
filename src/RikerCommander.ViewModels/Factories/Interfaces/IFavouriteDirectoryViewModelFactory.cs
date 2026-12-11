using RikerCommander.ViewModels.Interfaces.MainWindow.Directories;

namespace RikerCommander.ViewModels.Factories.Interfaces;

public interface IFavouriteDirectoryViewModelFactory
{
    IFavouriteDirectoryViewModel Create(string directory);
}