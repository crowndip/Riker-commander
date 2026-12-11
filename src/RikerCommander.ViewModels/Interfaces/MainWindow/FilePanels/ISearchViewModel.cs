using System;

namespace RikerCommander.ViewModels.Interfaces.MainWindow.FilePanels;

public interface ISearchViewModel
{
    string SearchText { get; set; }

    bool IsSearchCaseSensitive { get; set; }

    bool IsRegexSearchEnabled { get; set; }

    bool IsSearchEnabled { get; set; }

    bool IsRecursiveSearchEnabled { get; set; }

    event EventHandler<EventArgs> SearchSettingsChanged;

    INodeSpecification GetSpecification();

    void ToggleSearch();
}