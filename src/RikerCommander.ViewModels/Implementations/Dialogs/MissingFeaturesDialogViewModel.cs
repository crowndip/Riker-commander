using System.Collections.Generic;

namespace RikerCommander.ViewModels.Implementations.Dialogs;

public sealed class MissingFeaturesDialogViewModel : DialogViewModelBase
{
    public string Scope => "High-level remaining work. Archives are intentionally read-only; remote-transfer enhancements are deferred.";

    public IReadOnlyList<string> Features { get; } = new[]
    {
        "Windows integration: default file associations, native property sheets and email attachments.",
        "Local transfers: remaining advanced options and byte-offset resume.",
        "Search: full legacy search syntax, additional encodings and plugin-based content search.",
        "Archive reading: encrypted-archive password prompts and broader format support.",
        "Comparison and synchronization: by-content sync and more text/binary comparison options.",
        "Multi-rename: complete mask/token language and external-editor name lists.",
        "Viewer: additional formats, encodings and viewer plugins.",
        "Display: true in-pane tree, distinct brief layouts and richer custom views.",
        "Configuration: visual menu, toolbar, hotkey and user-command editors.",
        "Supporting tools: advanced attributes, split/combine validation and printing options.",
        "Compatibility: native plugin/configuration interchange and legacy peer protocols.",
        "Help: integrated context-sensitive help and a complete live shortcut reference."
    };
}
