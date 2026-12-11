using System.Collections.Generic;
using RikerCommander.Services.Abstractions.Models;

namespace RikerCommander.Services.Abstractions;

public interface ISuggestionsService
{
    IEnumerable<SuggestionModel> GetSuggestions(string substring);
}