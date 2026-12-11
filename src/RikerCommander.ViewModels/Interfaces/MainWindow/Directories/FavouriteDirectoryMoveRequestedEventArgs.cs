using System;

namespace RikerCommander.ViewModels.Interfaces.MainWindow.Directories;

public class FavouriteDirectoryMoveRequestedEventArgs : EventArgs
{
    public IFavouriteDirectoryViewModel Target { get; }

    public FavouriteDirectoryMoveRequestedEventArgs(IFavouriteDirectoryViewModel target)
    {
        Target = target;
    }
}