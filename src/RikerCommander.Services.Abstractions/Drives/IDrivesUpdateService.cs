using System.Collections.Generic;

namespace RikerCommander.Services.Abstractions.Drives;

public interface IDrivesUpdateService
{
    void SetDirectories(IReadOnlyCollection<string> directories);

    void Start();
}