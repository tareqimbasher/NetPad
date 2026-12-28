using System.ComponentModel;
using System.IO;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace NetPad.Utilities;

/// <summary>
/// Provides access to some native Unix APIs.
/// </summary>
/// <remarks>The .NET APIs that take a UnixFileMode need .NET 7, and this project targets an older version.</remarks>
internal static class UnixNative
{
    private const uint OwnerOnlyDirectoryMode = 0b111_000_000;
    private const uint OwnerOnlyFileMode = 0b110_000_000;

    public static void CreateOwnerOnlyDirectory(string path)
    {
        // The result is ignored because the folder may already exist. If it is missing, SetOwnerOnlyDirectory fails.
        _ = mkdir(path, OwnerOnlyDirectoryMode);
        SetOwnerOnlyDirectory(path);
    }

    public static void SetOwnerOnlyDirectory(string path)
    {
        if (new DirectoryInfo(path).LinkTarget != null)
        {
            throw new IOException($"Folder '{path}' is a symbolic link, which could point outside the user's control.");
        }

        if (chmod(path, OwnerOnlyDirectoryMode) != 0)
        {
            var error = new Win32Exception(Marshal.GetLastWin32Error());
            throw new IOException(
                $"Could not make folder '{path}' private to the current user: {error.Message}. Check who owns it.",
                error);
        }
    }

    public static FileStream CreateOwnerOnlyFile(string path)
    {
        // The mode only applies to a new file.
        File.Delete(path);

        var descriptor = creat(path, OwnerOnlyFileMode);
        if (descriptor < 0)
        {
            var error = new Win32Exception(Marshal.GetLastWin32Error());
            throw new IOException($"Could not create file '{path}': {error.Message}", error);
        }

        return new FileStream(new SafeFileHandle((IntPtr)descriptor, ownsHandle: true), FileAccess.Write);
    }

    [DllImport("libc", SetLastError = true)]
    private static extern int mkdir([MarshalAs(UnmanagedType.LPUTF8Str)] string path, uint mode);

    [DllImport("libc", SetLastError = true)]
    private static extern int chmod([MarshalAs(UnmanagedType.LPUTF8Str)] string path, uint mode);

    [DllImport("libc", SetLastError = true)]
    private static extern int creat([MarshalAs(UnmanagedType.LPUTF8Str)] string path, uint mode);
}
