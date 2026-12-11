using System.Collections.Generic;

namespace RikerCommander.Services.Abstractions;

public interface ITextEditorService
{
    string GetExecutable();

    void SetExecutable(string executable);

    void OpenFiles(IEnumerable<string> paths);
}
