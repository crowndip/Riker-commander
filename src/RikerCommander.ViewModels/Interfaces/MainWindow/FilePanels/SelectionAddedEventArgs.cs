using System;

namespace RikerCommander.ViewModels.Interfaces.MainWindow.FilePanels;

public class SelectionAddedEventArgs : EventArgs
{
    public string NodePath { get; }

    public SelectionAddedEventArgs(string nodePath)
    {
        NodePath = nodePath;
    }
}