using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;

namespace RikerCommander.Native;

/// <summary>
/// Shows the native Windows Explorer context menu (IContextMenu) for file system items.
/// </summary>
[SupportedOSPlatform("windows")]
public static class WindowsShellContextMenu
{
    private const uint FirstCommandId = 1;
    private const uint LastCommandId = 0x7FFF;

    private const uint CmfNormal = 0x0;
    private const uint CmfExplore = 0x4;
    private const uint CmfExtendedVerbs = 0x100;

    private const uint TpmRightButton = 0x2;
    private const uint TpmReturnCmd = 0x100;

    private const int CmicMaskUnicode = 0x4000;
    private const int CmicMaskShiftDown = 0x10000000;
    private const int CmicMaskControlDown = 0x40000000;
    private const int CmicMaskPtInvoke = 0x20000000;
    private const int SwShowNormal = 1;

    private const uint WmNull = 0x0000;
    private const uint WmDrawItem = 0x002B;
    private const uint WmMeasureItem = 0x002C;
    private const uint WmInitMenuPopup = 0x0117;
    private const uint WmMenuChar = 0x0120;

    private static readonly UIntPtr SubclassId = new(0x52494B52);

    private static Guid _iidShellFolder = new("000214E6-0000-0000-C000-000000000046");
    private static Guid _iidContextMenu = new("000214E4-0000-0000-C000-000000000046");

    /// <summary>
    /// Shows the shell context menu for <paramref name="paths"/> at the given screen position (physical pixels)
    /// and runs the chosen command. All paths should share the same parent directory; others are ignored.
    /// </summary>
    /// <returns><c>true</c> if the menu was shown.</returns>
    public static bool Show(IntPtr ownerWindow, IReadOnlyList<string> paths, int screenX, int screenY, bool extendedVerbs)
    {
        if (ownerWindow == IntPtr.Zero || paths is null || paths.Count == 0)
        {
            return false;
        }

        var absolutePidls = new List<IntPtr>();
        var childPidls = new List<IntPtr>();
        IShellFolder parentFolder = null;
        object contextMenuObject = null;
        var menu = IntPtr.Zero;
        try
        {
            var parentDirectory = GetParentDirectory(paths[0]);
            foreach (var path in paths.Where(p => string.Equals(GetParentDirectory(p), parentDirectory, StringComparison.OrdinalIgnoreCase)))
            {
                if (SHParseDisplayName(path, IntPtr.Zero, out var pidl, 0, out _) != 0 || pidl == IntPtr.Zero)
                {
                    continue;
                }

                absolutePidls.Add(pidl);
                if (SHBindToParent(pidl, ref _iidShellFolder, out var folder, out var childPidl) != 0 || folder is null)
                {
                    continue;
                }

                if (parentFolder is null)
                {
                    parentFolder = folder;
                }
                else
                {
                    Marshal.ReleaseComObject(folder);
                }

                childPidls.Add(childPidl);
            }

            if (parentFolder is null || childPidls.Count == 0)
            {
                return false;
            }

            if (parentFolder.GetUIObjectOf(ownerWindow, (uint)childPidls.Count, childPidls.ToArray(),
                    ref _iidContextMenu, IntPtr.Zero, out var contextMenuPointer) != 0 || contextMenuPointer == IntPtr.Zero)
            {
                return false;
            }

            try
            {
                contextMenuObject = Marshal.GetObjectForIUnknown(contextMenuPointer);
            }
            finally
            {
                Marshal.Release(contextMenuPointer);
            }

            var contextMenu = (IContextMenu)contextMenuObject;
            menu = CreatePopupMenu();
            if (menu == IntPtr.Zero)
            {
                return false;
            }

            var flags = CmfNormal | CmfExplore | (extendedVerbs ? CmfExtendedVerbs : 0);
            if (contextMenu.QueryContextMenu(menu, 0, FirstCommandId, LastCommandId, flags) < 0)
            {
                return false;
            }

            var command = TrackMenu(ownerWindow, menu, contextMenuObject, screenX, screenY);
            if (command >= FirstCommandId)
            {
                InvokeCommand(contextMenu, ownerWindow, command - FirstCommandId, parentDirectory, screenX, screenY);
            }

            return true;
        }
        finally
        {
            if (menu != IntPtr.Zero)
            {
                DestroyMenu(menu);
            }

            if (contextMenuObject is not null)
            {
                Marshal.ReleaseComObject(contextMenuObject);
            }

            if (parentFolder is not null)
            {
                Marshal.ReleaseComObject(parentFolder);
            }

            foreach (var pidl in absolutePidls)
            {
                Marshal.FreeCoTaskMem(pidl);
            }
        }
    }

    private static string GetParentDirectory(string path)
    {
        var trimmed = Path.TrimEndingDirectorySeparator(path ?? string.Empty);
        return Path.GetDirectoryName(trimmed) ?? string.Empty;
    }

    private static uint TrackMenu(IntPtr ownerWindow, IntPtr menu, object contextMenuObject, int x, int y)
    {
        var contextMenu2 = contextMenuObject as IContextMenu2;
        var contextMenu3 = contextMenuObject as IContextMenu3;

        // Submenus such as "Send to" and "Open with" are populated lazily through owner window messages.
        SubclassProc subclassProc = (hWnd, message, wParam, lParam, _, _) =>
        {
            if (message is WmInitMenuPopup or WmDrawItem or WmMeasureItem or WmMenuChar)
            {
                if (contextMenu3 is not null &&
                    contextMenu3.HandleMenuMsg2(message, wParam, lParam, out var result) == 0)
                {
                    return result;
                }

                if (message != WmMenuChar && contextMenu2 is not null &&
                    contextMenu2.HandleMenuMsg(message, wParam, lParam) == 0)
                {
                    return message == WmInitMenuPopup ? IntPtr.Zero : new IntPtr(1);
                }
            }

            return DefSubclassProc(hWnd, message, wParam, lParam);
        };

        var subclassed = (contextMenu2 is not null || contextMenu3 is not null) &&
                         SetWindowSubclass(ownerWindow, subclassProc, SubclassId, UIntPtr.Zero);
        try
        {
            SetForegroundWindow(ownerWindow);
            var command = TrackPopupMenuEx(menu, TpmReturnCmd | TpmRightButton, x, y, ownerWindow, IntPtr.Zero);
            PostMessage(ownerWindow, WmNull, IntPtr.Zero, IntPtr.Zero);
            return command;
        }
        finally
        {
            if (subclassed)
            {
                RemoveWindowSubclass(ownerWindow, subclassProc, SubclassId);
            }

            GC.KeepAlive(subclassProc);
        }
    }

    private static void InvokeCommand(IContextMenu contextMenu, IntPtr ownerWindow, uint commandOffset,
        string directory, int x, int y)
    {
        var directoryPointer = Marshal.StringToHGlobalUni(directory);
        var directoryAnsiPointer = Marshal.StringToHGlobalAnsi(directory);
        try
        {
            var mask = CmicMaskUnicode | CmicMaskPtInvoke;
            if ((GetKeyState(0x10) & 0x8000) != 0) mask |= CmicMaskShiftDown;
            if ((GetKeyState(0x11) & 0x8000) != 0) mask |= CmicMaskControlDown;
            var info = new CMINVOKECOMMANDINFOEX
            {
                cbSize = Marshal.SizeOf<CMINVOKECOMMANDINFOEX>(),
                fMask = mask,
                hwnd = ownerWindow,
                lpVerb = new IntPtr(commandOffset),
                lpVerbW = new IntPtr(commandOffset),
                lpDirectory = directoryAnsiPointer,
                lpDirectoryW = directoryPointer,
                nShow = SwShowNormal,
                ptInvoke = new POINT { X = x, Y = y }
            };
            contextMenu.InvokeCommand(ref info);
        }
        finally
        {
            Marshal.FreeHGlobal(directoryPointer);
            Marshal.FreeHGlobal(directoryAnsiPointer);
        }
    }

    private delegate IntPtr SubclassProc(IntPtr hWnd, uint message, IntPtr wParam, IntPtr lParam,
        UIntPtr idSubclass, UIntPtr refData);

    [StructLayout(LayoutKind.Sequential)]
    private struct POINT
    {
        public int X;
        public int Y;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct CMINVOKECOMMANDINFOEX
    {
        public int cbSize;
        public int fMask;
        public IntPtr hwnd;
        public IntPtr lpVerb;
        public IntPtr lpParameters;
        public IntPtr lpDirectory;
        public int nShow;
        public int dwHotKey;
        public IntPtr hIcon;
        public IntPtr lpTitle;
        public IntPtr lpVerbW;
        public IntPtr lpParametersW;
        public IntPtr lpDirectoryW;
        public IntPtr lpTitleW;
        public POINT ptInvoke;
    }

    [ComImport]
    [Guid("000214E6-0000-0000-C000-000000000046")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IShellFolder
    {
        [PreserveSig] int ParseDisplayName(IntPtr hwnd, IntPtr pbc, [MarshalAs(UnmanagedType.LPWStr)] string pszDisplayName,
            IntPtr pchEaten, out IntPtr ppidl, IntPtr pdwAttributes);
        [PreserveSig] int EnumObjects(IntPtr hwnd, int grfFlags, out IntPtr ppenumIdList);
        [PreserveSig] int BindToObject(IntPtr pidl, IntPtr pbc, ref Guid riid, out IntPtr ppv);
        [PreserveSig] int BindToStorage(IntPtr pidl, IntPtr pbc, ref Guid riid, out IntPtr ppv);
        [PreserveSig] int CompareIDs(IntPtr lParam, IntPtr pidl1, IntPtr pidl2);
        [PreserveSig] int CreateViewObject(IntPtr hwndOwner, ref Guid riid, out IntPtr ppv);
        [PreserveSig] int GetAttributesOf(uint cidl, IntPtr apidl, ref uint rgfInOut);
        [PreserveSig] int GetUIObjectOf(IntPtr hwndOwner, uint cidl,
            [MarshalAs(UnmanagedType.LPArray, SizeParamIndex = 1)] IntPtr[] apidl,
            ref Guid riid, IntPtr rgfReserved, out IntPtr ppv);
        [PreserveSig] int GetDisplayNameOf(IntPtr pidl, uint uFlags, IntPtr pName);
        [PreserveSig] int SetNameOf(IntPtr hwnd, IntPtr pidl, [MarshalAs(UnmanagedType.LPWStr)] string pszName,
            uint uFlags, out IntPtr ppidlOut);
    }

    [ComImport]
    [Guid("000214E4-0000-0000-C000-000000000046")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IContextMenu
    {
        [PreserveSig] int QueryContextMenu(IntPtr hmenu, uint indexMenu, uint idCmdFirst, uint idCmdLast, uint uFlags);
        [PreserveSig] int InvokeCommand(ref CMINVOKECOMMANDINFOEX pici);
        [PreserveSig] int GetCommandString(UIntPtr idCmd, uint uType, IntPtr pReserved, IntPtr pszName, uint cchMax);
    }

    [ComImport]
    [Guid("000214F4-0000-0000-C000-000000000046")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IContextMenu2
    {
        [PreserveSig] int QueryContextMenu(IntPtr hmenu, uint indexMenu, uint idCmdFirst, uint idCmdLast, uint uFlags);
        [PreserveSig] int InvokeCommand(ref CMINVOKECOMMANDINFOEX pici);
        [PreserveSig] int GetCommandString(UIntPtr idCmd, uint uType, IntPtr pReserved, IntPtr pszName, uint cchMax);
        [PreserveSig] int HandleMenuMsg(uint uMsg, IntPtr wParam, IntPtr lParam);
    }

    [ComImport]
    [Guid("BCFCE0A0-EC17-11D0-8D10-00A0C90F2719")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IContextMenu3
    {
        [PreserveSig] int QueryContextMenu(IntPtr hmenu, uint indexMenu, uint idCmdFirst, uint idCmdLast, uint uFlags);
        [PreserveSig] int InvokeCommand(ref CMINVOKECOMMANDINFOEX pici);
        [PreserveSig] int GetCommandString(UIntPtr idCmd, uint uType, IntPtr pReserved, IntPtr pszName, uint cchMax);
        [PreserveSig] int HandleMenuMsg(uint uMsg, IntPtr wParam, IntPtr lParam);
        [PreserveSig] int HandleMenuMsg2(uint uMsg, IntPtr wParam, IntPtr lParam, out IntPtr plResult);
    }

    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    private static extern int SHParseDisplayName(string pszName, IntPtr pbc, out IntPtr ppidl, uint sfgaoIn, out uint psfgaoOut);

    [DllImport("shell32.dll")]
    private static extern int SHBindToParent(IntPtr pidl, ref Guid riid,
        [MarshalAs(UnmanagedType.Interface)] out IShellFolder ppv, out IntPtr ppidlLast);

    [DllImport("user32.dll")]
    private static extern IntPtr CreatePopupMenu();

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool DestroyMenu(IntPtr hMenu);

    [DllImport("user32.dll")]
    private static extern uint TrackPopupMenuEx(IntPtr hMenu, uint uFlags, int x, int y, IntPtr hwnd, IntPtr lptpm);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetForegroundWindow(IntPtr hWnd);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool PostMessage(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);

    [DllImport("user32.dll")]
    private static extern short GetKeyState(int virtualKey);

    [DllImport("comctl32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetWindowSubclass(IntPtr hWnd, SubclassProc pfnSubclass, UIntPtr uIdSubclass, UIntPtr dwRefData);

    [DllImport("comctl32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool RemoveWindowSubclass(IntPtr hWnd, SubclassProc pfnSubclass, UIntPtr uIdSubclass);

    [DllImport("comctl32.dll")]
    private static extern IntPtr DefSubclassProc(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);
}
