using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

internal static class Native
{
    [StructLayout(LayoutKind.Sequential)]
    internal struct RawDevice
    {
        public ushort UsagePage, Usage;
        public uint Flags;
        public IntPtr Target;
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct RawHeader
    {
        public uint Type, Size;
        public IntPtr Device, Param;
    }

    [StructLayout(LayoutKind.Explicit, Size = 24)]
    internal struct RawMouse
    {
        [FieldOffset(0)] public ushort Flags;
        [FieldOffset(4)] public ushort ButtonFlags;
        [FieldOffset(12)] public int X;
        [FieldOffset(16)] public int Y;
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct RawInput { public RawHeader Header; public RawMouse Mouse; }

    internal const int WmShowSettings = 0x8001;
    internal const string MessageWindowTitle = "DualMouse.MessageWindow";

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    internal static extern IntPtr FindWindowEx(IntPtr hwndParent, IntPtr hwndChildAfter, string lpszClass, string lpszWindow);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static extern bool PostMessage(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam);

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static extern bool RegisterRawInputDevices(RawDevice[] devices, uint count, uint size);

    [DllImport("user32.dll")]
    internal static extern uint GetRawInputData(IntPtr handle, uint command, IntPtr data,
        ref uint size, uint headerSize);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern uint GetRawInputDeviceInfo(IntPtr device, uint command, StringBuilder data, ref uint size);

    [DllImport("user32.dll")]
    internal static extern int GetSystemMetrics(int index);

    [DllImport("user32.dll")]
    internal static extern int SwapMouseButton([MarshalAs(UnmanagedType.Bool)] bool swap);

    [DllImport("user32.dll")]
    private static extern short GetAsyncKeyState(int vKey);

    internal static bool IsSwapped() { return GetSystemMetrics(23) != 0; }

    internal static bool AnyMouseButtonDown()
    {
        return (GetAsyncKeyState(0x01) & 0x8000) != 0 ||
               (GetAsyncKeyState(0x02) & 0x8000) != 0 ||
               (GetAsyncKeyState(0x04) & 0x8000) != 0 ||
               (GetAsyncKeyState(0x05) & 0x8000) != 0 ||
               (GetAsyncKeyState(0x06) & 0x8000) != 0;
    }

    // Precision touchpad mouse packets can omit hDevice. Zero already means
    // "no active mouse" in the switch engine. Never pass this token to Win32.
    private static readonly IntPtr TouchpadToken = new IntPtr(-1);
    internal const string TouchpadPath = "DualMouse:PrecisionTouchpad";

    internal static IntPtr MouseSource(IntPtr handle)
    {
        return handle == IntPtr.Zero ? TouchpadToken : handle;
    }

    internal static string DevicePath(IntPtr device)
    {
        if (device == TouchpadToken) return TouchpadPath;
        uint count = 0;
        const uint deviceName = 0x20000007;
        if (GetRawInputDeviceInfo(device, deviceName, null, ref count) == UInt32.MaxValue || count == 0)
            return null;
        var name = new StringBuilder((int)count);
        return GetRawInputDeviceInfo(device, deviceName, name, ref count) == UInt32.MaxValue
            ? null : name.ToString();
    }

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    internal static extern IntPtr CreateFile(string fileName, uint desiredAccess, uint shareMode,
        IntPtr securityAttributes, uint creationDisposition, uint flagsAndAttributes, IntPtr templateFile);

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static extern bool CloseHandle(IntPtr handle);

    [DllImport("hid.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static extern bool HidD_GetProductString(IntPtr hidDeviceObject, byte[] buffer, uint bufferLength);

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static extern bool DestroyIcon(IntPtr hIcon);
}
