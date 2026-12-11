using System.Collections.Generic;
using RikerCommander.Services.Abstractions.Models.MultiRename;

namespace RikerCommander.Services.Abstractions;

public interface IMultiRenamePresetService
{
    IReadOnlyList<MultiRenamePreset> GetPresets();

    bool TryGetPreset(string name, out MultiRenameRule rule);

    void SavePreset(string name, MultiRenameRule rule);

    bool DeletePreset(string name);
}