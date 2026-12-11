using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;

namespace RikerCommander.Ui.Tests.Common;

public static class Keyboard
{
    public static void PressKey(TopLevel topLevel, Key key, RawInputModifiers modifiers = RawInputModifiers.None)
    {
        KeyDown(topLevel, key, modifiers);
        KeyUp(topLevel, key, modifiers);
    }

    public static void KeyDown(TopLevel topLevel, Key key, RawInputModifiers modifiers = RawInputModifiers.None) =>
        topLevel.KeyPress(key, modifiers, PhysicalKey.None, null);

    public static void KeyUp(TopLevel topLevel, Key key, RawInputModifiers modifiers = RawInputModifiers.None) =>
        topLevel.KeyRelease(key, modifiers, PhysicalKey.None, null);
}