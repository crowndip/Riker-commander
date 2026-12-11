using System;
using System.ComponentModel;
using System.IO;
using System.Runtime.InteropServices;
using RikerCommander.Services.Environment.Interfaces;

namespace RikerCommander.Services.Environment.Implementations;

public class EnvironmentPathService : IEnvironmentPathService
{
    public string GetDirectoryName(string path) => Path.GetDirectoryName(path);

    public string Combine(string path1, string path2) => Path.Combine(path1, path2);

    public string GetRelativePath(string relativeTo, string path) => Path.GetRelativePath(relativeTo, path);

    public string GetFileNameWithoutExtension(string path) => Path.GetFileNameWithoutExtension(path);

    public string GetFileName(string path) => Path.GetFileName(path);

    public string GetExtension(string path) => Path.GetExtension(path);

    public char GetDirectorySeparator() => Path.DirectorySeparatorChar;

    public string GetNetworkPath(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        if (!OperatingSystem.IsWindows() || path.StartsWith(@"\\", StringComparison.Ordinal))
        {
            return path;
        }

        const int notConnected = 2250;
        const int moreData = 234;
        var size = 0;
        var result = WNetGetUniversalName(path, 1, IntPtr.Zero, ref size);
        if (result == notConnected)
        {
            return path;
        }
        if (result != moreData)
        {
            throw new Win32Exception(result, $"Unable to resolve the network path for '{path}'.");
        }
        if (size <= IntPtr.Size)
        {
            throw new InvalidOperationException("Windows returned an invalid network-path buffer size.");
        }

        var buffer = Marshal.AllocHGlobal(size);
        try
        {
            result = WNetGetUniversalName(path, 1, buffer, ref size);
            if (result != 0)
            {
                throw new Win32Exception(result, $"Unable to resolve the network path for '{path}'.");
            }
            return Marshal.PtrToStringUni(Marshal.ReadIntPtr(buffer))
                ?? throw new InvalidOperationException("Windows returned an empty network path.");
        }
        finally
        {
            Marshal.FreeHGlobal(buffer);
        }
    }

    [DllImport("mpr.dll", EntryPoint = "WNetGetUniversalNameW", CharSet = CharSet.Unicode)]
    private static extern int WNetGetUniversalName(string localPath, int informationLevel,
        IntPtr buffer, ref int bufferSize);
}