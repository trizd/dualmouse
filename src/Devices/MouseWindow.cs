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

internal sealed class MouseWindow : NativeWindow, IDisposable
{
    internal event Action<IntPtr, Native.RawMouse> Input;
    internal event Action<IntPtr> DeviceChanged;
    internal event Action ShowRequested;
    private readonly int packetSize = Marshal.SizeOf(typeof(Native.RawInput));
    private readonly uint headerSize = (uint)Marshal.SizeOf(typeof(Native.RawHeader));
    private IntPtr buffer;

    private const int WmInput = 0x00FF;
    private const int WmInputDeviceChange = 0x00FE;
    private const int GidcRemoval = 2;
    private const uint RidInput = 0x10000003;
    private const uint RidevInputSinkAndNotify = 0x2100;

    internal static bool IsDeviceRemoval(int msg, IntPtr wParam)
    {
        return msg == WmInputDeviceChange && wParam.ToInt64() == GidcRemoval;
    }

    public MouseWindow()
    {
        buffer = Marshal.AllocHGlobal(packetSize);
        try
        {
            CreateHandle(new CreateParams { Parent = new IntPtr(-3), Caption = Native.MessageWindowTitle });
            var devices = new[] { new Native.RawDevice {
                UsagePage = 1, Usage = 2, Flags = RidevInputSinkAndNotify, Target = Handle
            } };
            if (!Native.RegisterRawInputDevices(devices, 1, (uint)Marshal.SizeOf(typeof(Native.RawDevice))))
                throw new Win32Exception();
        }
        catch
        {
            Dispose();
            throw;
        }
    }

    protected override void WndProc(ref Message message)
    {
        if (message.Msg == WmInput)
        {
            uint size = (uint)packetSize;
            if (Native.GetRawInputData(message.LParam, RidInput, buffer, ref size, headerSize) == size &&
                size == packetSize)
            {
                IntPtr device = Marshal.ReadIntPtr(buffer, 8);
                if (Marshal.ReadInt32(buffer) == 0 && Input != null)
                {
                    int offset = (int)headerSize;
                    Input(Native.MouseSource(device), new Native.RawMouse
                    {
                        Flags = (ushort)Marshal.ReadInt16(buffer, offset),
                        ButtonFlags = (ushort)Marshal.ReadInt16(buffer, offset + 4),
                        X = Marshal.ReadInt32(buffer, offset + 12),
                        Y = Marshal.ReadInt32(buffer, offset + 16)
                    });
                }
            }
        }
        else if (IsDeviceRemoval(message.Msg, message.WParam) && DeviceChanged != null)
        {
            DeviceChanged(message.LParam);
        }
        else if (message.Msg == Native.WmShowSettings && ShowRequested != null)
        {
            ShowRequested();
        }

        base.WndProc(ref message);
    }

    public void Dispose()
    {
        if (buffer == IntPtr.Zero) return;
        DestroyHandle();
        Marshal.FreeHGlobal(buffer);
        buffer = IntPtr.Zero;
    }
}
