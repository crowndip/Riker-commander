using System;
using System.Collections.Generic;

namespace RikerCommander.Avalonia.Interfaces;

public enum ClipboardDropEffect
{
    Copy,
    Move
}

/// <summary>
/// File list read from the clipboard together with the intended drop effect.
/// <see cref="ChangeToken"/> identifies the clipboard contents when the platform exposes it.
/// </summary>
public sealed record ClipboardFilesSnapshot(
    IReadOnlyList<string> Files,
    ClipboardDropEffect Effect,
    long? ChangeToken = null)
{
    public static ClipboardFilesSnapshot Empty { get; } =
        new(Array.Empty<string>(), ClipboardDropEffect.Copy);
}
