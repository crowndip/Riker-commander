using RikerCommander.Services.Abstractions.Models.Enums;

namespace RikerCommander.Services.Abstractions.Models.State;

public class SortingSettingsStateModel
{
    public SortingMode SortingMode { get; set; }

    public bool IsAscending { get; set; }
}