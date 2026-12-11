using RikerCommander.Services.Abstractions.Models;
using RikerCommander.ViewModels.Interfaces.MainWindow.FilePanels;

namespace RikerCommander.ViewModels.Factories.Interfaces;

public interface ISuggestedPathViewModelFactory
{
    ISuggestedPathViewModel Create(string searchText, SuggestionModel model);
}