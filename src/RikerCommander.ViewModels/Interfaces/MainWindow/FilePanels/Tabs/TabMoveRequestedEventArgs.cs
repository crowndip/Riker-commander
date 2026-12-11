using System;

namespace RikerCommander.ViewModels.Interfaces.MainWindow.FilePanels.Tabs;

public class TabMoveRequestedEventArgs : EventArgs
{
    public ITabViewModel Target { get; }

    public TabMoveRequestedEventArgs(ITabViewModel target)
    {
        Target = target;
    }
}