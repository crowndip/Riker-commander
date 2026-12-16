using System.Collections.Generic;

namespace RikerCommander.DataAccess.Models;

public sealed class TextEditorSettings
{
    public string Executable { get; set; }

    public Dictionary<string, string> ExtensionEditors { get; set; } = new();
}
