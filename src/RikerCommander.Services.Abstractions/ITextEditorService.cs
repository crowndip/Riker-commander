using System.Collections.Generic;

namespace RikerCommander.Services.Abstractions;

public interface ITextEditorService
{
    string GetExecutable();

    void SetExecutable(string executable);

    IReadOnlyDictionary<string, string> GetExtensionEditors();

    void SaveSettings(string executable, IReadOnlyDictionary<string, string> extensionEditors);

    void OpenFiles(IEnumerable<string> paths);

    void OpenAssociatedFiles(IEnumerable<string> paths);
}
