using System;
using RikerCommander.Services.Abstractions.Models.Enums;

namespace RikerCommander.ViewModels.Interfaces.MainWindow.FilePanels.Tabs;

public interface IFileSystemNodesSortingViewModel
{
    SortingMode SortingColumn { get; set; }

    bool IsSortingByAscendingEnabled { get; }

    void ToggleSortingDirection();

    event EventHandler<EventArgs> SortingSettingsChanged;
}