// SPDX-License-Identifier: GPL-3.0-only
using System.Diagnostics;
using System.Runtime.InteropServices;

namespace SMT;

internal static class PackageChecks
{
    // Map the PE only as a resource file. No installer or application code runs.
    [DllImport("kernel32", CharSet = CharSet.Unicode, SetLastError = true)]
    static extern IntPtr LoadLibraryEx(string path, IntPtr file, uint flags);
    [DllImport("kernel32", CharSet = CharSet.Unicode)]
    static extern IntPtr FindResource(IntPtr module, IntPtr name, IntPtr type);
    [DllImport("kernel32")]
    static extern IntPtr LoadResource(IntPtr module, IntPtr resource);
    [DllImport("kernel32")]
    static extern IntPtr LockResource(IntPtr data);
    [DllImport("kernel32")]
    static extern int SizeofResource(IntPtr module, IntPtr resource);
    [DllImport("kernel32")]
    static extern bool FreeLibrary(IntPtr module);

    static byte[] Resource(IntPtr module, int type, int id)
    {
        var handle = FindResource(module, id, type);
        if (handle == IntPtr.Zero) throw new InvalidDataException($"Missing resource {type}/{id}");
        var address = LockResource(LoadResource(module, handle));
        if (address == IntPtr.Zero) throw new InvalidDataException($"Cannot load resource {type}/{id}");
        var bytes = new byte[SizeofResource(module, handle)];
        Marshal.Copy(address, bytes, 0, bytes.Length);
        return bytes;
    }

    public static void Verify(string version, string package, string? payload)
    {
        var path = Path.GetFullPath(package);
        var info = FileVersionInfo.GetVersionInfo(path);
        if (info.ProductVersion != version || info.ProductName != "Stellaris Multiplayer Toolkit")
            throw new InvalidDataException($"Unexpected package identity: {path}, {info.ProductName} {info.ProductVersion}");
        var module = LoadLibraryEx(path, IntPtr.Zero, 0x02 | 0x20);
        if (module == IntPtr.Zero) throw new IOException($"Cannot map {path}");
        try
        {
            var group = Resource(module, 14, 1);
            var icon = File.ReadAllBytes("Desktop/Assets/smt.ico");
            var count = BitConverter.ToUInt16(icon, 4);
            if (count != 20 || BitConverter.ToUInt16(group, 4) != count)
                throw new InvalidDataException("Incomplete icon set");
            for (int i = 0; i < count; i++)
            {
                int id = BitConverter.ToUInt16(group, 6 + i * 14 + 12);
                int length = BitConverter.ToInt32(icon, 6 + i * 16 + 8);
                int offset = BitConverter.ToInt32(icon, 6 + i * 16 + 12);
                if (!icon.AsSpan(offset, length).SequenceEqual(Resource(module, 3, id)))
                    throw new InvalidDataException($"Icon frame {i} differs from source");
            }
            if (payload != null && !Resource(module, 10, 101).AsSpan().SequenceEqual(File.ReadAllBytes(payload)))
                throw new InvalidDataException($"Embedded file differs from {payload}");
            Console.WriteLine($"PASS {Path.GetFileName(path)} {version} identity, icons and resources");
        }
        finally { FreeLibrary(module); }
    }
}
