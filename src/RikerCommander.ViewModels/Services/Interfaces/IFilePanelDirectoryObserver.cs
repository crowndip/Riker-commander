using System;

namespace RikerCommander.ViewModels.Services.Interfaces;

public interface IFilePanelDirectoryObserver
{
    string CurrentDirectory { get; set; }

    event EventHandler<EventArgs> CurrentDirectoryChanged;
}