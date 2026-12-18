using System;
using System.IO;
using System.Runtime.InteropServices;
using RikerCommander.ViewModels.Services.Interfaces;

namespace RikerCommander.ViewModels.Windows.ShellIcons;

public sealed class WindowsShellOpenWithService : IShellOpenWithService
{
    private const uint AllowRegistration = 0x00000001;
    private const uint RegisterExtension = 0x00000002;
    private const uint OpenWithExecute = 0x00000004;

    public bool TryShowOpenWith(string path)
    {
        if (string.IsNullOrWhiteSpace(path) || (!File.Exists(path) && !Directory.Exists(path)))
        {
            return false;
        }

        var info = new OpenAsInfo
        {
            FilePath = path,
            Flags = AllowRegistration | RegisterExtension | OpenWithExecute
        };
        Marshal.ThrowExceptionForHR(SHOpenWithDialog(IntPtr.Zero, ref info));
        return true;
    }

    [DllImport("shell32.dll", CharSet = CharSet.Unicode, PreserveSig = true)]
    private static extern int SHOpenWithDialog(IntPtr parentWindow, ref OpenAsInfo info);

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct OpenAsInfo
    {
        [MarshalAs(UnmanagedType.LPWStr)]
        public string FilePath;

        [MarshalAs(UnmanagedType.LPWStr)]
        public string ClassName;

        public uint Flags;
    }
}
